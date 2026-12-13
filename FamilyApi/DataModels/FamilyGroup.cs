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
    }
}
