namespace FamilyApi
{
    // Bound from the "Mail" configuration section, e.g. environment variables Mail__Host, Mail__Password
    public class MailSettings
    {
        public string? Host { get; set; }
        public int Port { get; set; } = 587;
        public bool EnableSsl { get; set; } = true;
        public string? User { get; set; }
        public string? Password { get; set; }
        public string? From { get; set; }
        public string FromName { get; set; } = "FamilyApp";
        // Where the greeting emails link to
        public string SiteUrl { get; set; } = "https://mivvea.github.io/FamilyApp/";
        // Greetings go out on the user's local date, from this hour on
        public string TimeZone { get; set; } = "Europe/Warsaw";
        public int SendHour { get; set; } = 8;
        // MM-dd
        public string ChristmasDate { get; set; } = "12-25";
        // Off by default: greetings then go out only when someone calls /Greetings/test or /Greetings/run
        public bool AutoSend { get; set; }
        // Lets an outside scheduler call /Greetings/run when the host puts the app to sleep. Empty disables it.
        public string? RunKey { get; set; }
    }
}
