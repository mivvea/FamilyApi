using MongoDB.Bson.Serialization.Attributes;

namespace FamilyApi.DataModels
{
    public class Memory : BaseItem
    {
        [BsonElement("date")]
        public DateTime Date { get; set; }

        [BsonElement("message")]
        public string? Message { get; set; }
    }
}