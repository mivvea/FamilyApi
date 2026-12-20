using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace FamilyApi.DataModels
{
    public class User
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public  string? Id { get; set; }
        public required string Name { get; set; }
        public required string PasswordHash { get; set; }
        public string? Photo { get; set; }
        public int? DarkMode { get; set; }
        public string? Background { get; set; }
        public string? Color { get; set; }
        public string? Email { get; set; }
        // yyyy-MM-dd
        public string? Birthday { get; set; }
        // Which year-in-review style to show: auto, classic, christmas or birthday
        public string? StoryTheme { get; set; }
        // When the website last checked in, so family members can see who is online
        public DateTime? LastSeenAt { get; set; }
        // Greetings already emailed, like "christmas-2026", so each goes out once
        public List<string>? GreetingsSent { get; set; }
    }
}
