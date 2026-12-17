using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace FamilyApi.DataModels
{
    public class FamilyGroup
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public string? Id { get; set; }

        [BsonElement("name")]
        public string Name { get; set; } = "";

        // Lower-case name, so "Family" and "family" are the same group
        [BsonElement("nameKey")]
        public string NameKey { get; set; } = "";

        [BsonElement("memberIds")]
        public List<string> MemberIds { get; set; } = [];

        [BsonElement("requestIds")]
        public List<string> RequestIds { get; set; } = [];

        [BsonElement("createdAt")]
        public DateTime? CreatedAt { get; set; }

        // The day the relationship or group began, yyyy-MM-dd
        [BsonElement("anniversary")]
        public string? Anniversary { get; set; }

        // Groups made before anniversaries existed fall back to when they were created
        [BsonIgnore]
        public string? EffectiveAnniversary => Anniversary ?? CreatedAt?.ToString("yyyy-MM-dd");
    }
}
