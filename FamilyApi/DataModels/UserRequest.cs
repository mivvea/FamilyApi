namespace FamilyApi.DataModels
{
    public class UserRequest
    {
        public required string Name { get; set; }
        public string? Password { get; set; }
        public string? Photo { get; set; }
        public int? DarkMode { get; set; }
        public string? Background { get; set; }
        public string? Color { get; set; }
        // Null keeps the current value, an empty string clears it
        public string? Email { get; set; }
        public string? Birthday { get; set; }
        public string? StoryTheme { get; set; }
    }
}
