namespace FamilyApi.Services
{
    // Birthdays and anniversaries are stored as text like 1990-05-31
    public static class DateRules
    {
        public const string Format = "yyyy-MM-dd";

        public static bool TryParse(string? value, out DateOnly date) =>
            DateOnly.TryParseExact(value?.Trim(), Format, out date);

        // From 1900 up to today
        public static bool IsValidPast(string? value) =>
            TryParse(value, out var date) && date.Year >= 1900 && date <= DateOnly.FromDateTime(DateTime.UtcNow);

        // Whole years from that date to the given year, if the date is valid
        public static int? YearsTo(string? value, int year) =>
            TryParse(value, out var date) ? year - date.Year : null;

        // People born on 29 February celebrate on the 28th in other years
        public static bool FallsOn(string? value, DateTime today)
        {
            if (!TryParse(value, out var date))
                return false;
            if (date.Month == 2 && date.Day == 29 && !DateTime.IsLeapYear(today.Year))
                return today.Month == 2 && today.Day == 28;
            return date.Month == today.Month && date.Day == today.Day;
        }
    }
}
