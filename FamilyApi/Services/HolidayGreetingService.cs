using FamilyApi.DataModels;
using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace FamilyApi.Services
{
    // Emails each user a greeting on Christmas and on their birthday, once per year
    public class HolidayGreetingService(
        IServiceScopeFactory scopes,
        IOptions<MailSettings> options,
        MailSender mail,
        ILogger<HolidayGreetingService> logger) : BackgroundService
    {
        private readonly MailSettings _settings = options.Value;

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            while (_settings.AutoSend && !stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await RunOnceAsync(DateTimeOffset.UtcNow, stoppingToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogError(ex, "Holiday greetings failed");
                }

                try
                {
                    await Task.Delay(TimeSpan.FromMinutes(30), stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }

        // Returns how many emails went out
        public async Task<int> RunOnceAsync(DateTimeOffset utcNow, CancellationToken cancellation = default)
        {
            if (!mail.IsConfigured)
                return 0;

            var now = TimeZoneInfo.ConvertTime(utcNow, FindZone()).DateTime;
            if (now.Hour < _settings.SendHour)
                return 0;

            using var scope = scopes.CreateScope();
            var database = scope.ServiceProvider.GetRequiredService<IMongoDatabase>();
            var access = new GroupAccess(database);
            var users = database.GetCollection<User>("users");
            var recipients = await users.Find(u => u.Email != null && u.Email != "").ToListAsync(cancellation);

            var sent = 0;
            foreach (var user in recipients)
            {
                foreach (var kind in DueGreetings(user, now))
                {
                    var key = $"{kind}-{now.Year}";
                    if (user.GreetingsSent?.Contains(key) == true)
                        continue;

                    try
                    {
                        var (subject, html) = GreetingMessages.Build(kind, user, now.Year, _settings.SiteUrl, await access.SignatureAsync(user));
                        await mail.SendAsync(user.Email!, subject, html);
                        // Remembered only after it went out, so a failed send is tried again later
                        await users.UpdateOneAsync(u => u.Id == user.Id, Builders<User>.Update.AddToSet(u => u.GreetingsSent, key), cancellationToken: cancellation);
                        sent++;
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        logger.LogError(ex, "Could not send the {Kind} greeting to {User}", kind, user.Name);
                    }
                }
            }
            return sent;
        }

        public IEnumerable<string> DueGreetings(User user, DateTime today)
        {
            if (today.ToString("MM-dd") == _settings.ChristmasDate)
                yield return GreetingMessages.Christmas;

            if (IsBirthday(user.Birthday, today))
                yield return GreetingMessages.Birthday;
        }

        // People born on 29 February celebrate on the 28th in other years
        public static bool IsBirthday(string? birthday, DateTime today)
        {
            if (!DateOnly.TryParseExact(birthday, "yyyy-MM-dd", out var date))
                return false;
            if (date.Month == 2 && date.Day == 29 && !DateTime.IsLeapYear(today.Year))
                return today.Month == 2 && today.Day == 28;
            return date.Month == today.Month && date.Day == today.Day;
        }

        private TimeZoneInfo FindZone()
        {
            try { return TimeZoneInfo.FindSystemTimeZoneById(_settings.TimeZone); }
            catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException) { return TimeZoneInfo.Utc; }
        }
    }
}
