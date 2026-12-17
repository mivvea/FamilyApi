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
            var groups = (await database.GetCollection<FamilyGroup>("groups").Find(Builders<FamilyGroup>.Filter.Empty).ToListAsync(cancellation))
                .Where(g => DateRules.FallsOn(g.EffectiveAnniversary, now))
                .ToList();

            var sent = 0;
            foreach (var user in recipients)
            {
                foreach (var (kind, key, group) in DueGreetings(user, now, groups))
                {
                    if (user.GreetingsSent?.Contains(key) == true)
                        continue;

                    try
                    {
                        var (subject, html) = GreetingMessages.Build(kind, user, now.Year, _settings.SiteUrl, await access.SignatureAsync(user), group);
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

        // What this user should get today. "groupsToday" are the groups whose anniversary is today.
        public IEnumerable<(string Kind, string Key, FamilyGroup? Group)> DueGreetings(User user, DateTime today, IEnumerable<FamilyGroup> groupsToday)
        {
            if (today.ToString("MM-dd") == _settings.ChristmasDate)
                yield return (GreetingMessages.Christmas, $"christmas-{today.Year}", null);

            if (DateRules.FallsOn(user.Birthday, today))
                yield return (GreetingMessages.Birthday, $"birthday-{today.Year}", null);

            foreach (var group in groupsToday.Where(g => user.Id != null && g.MemberIds.Contains(user.Id)))
                yield return (GreetingMessages.Anniversary, $"anniversary-{group.Id}-{today.Year}", group);
        }

        private TimeZoneInfo FindZone()
        {
            try { return TimeZoneInfo.FindSystemTimeZoneById(_settings.TimeZone); }
            catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException) { return TimeZoneInfo.Utc; }
        }
    }
}
