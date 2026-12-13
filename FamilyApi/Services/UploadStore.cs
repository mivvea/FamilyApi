using MongoDB.Bson;
using MongoDB.Driver;

namespace FamilyApi.Services
{
    // Files may only be read or deleted inside the Uploads folder
    public static class UploadStore
    {
        public static bool Contains(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                return false;

            var root = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "Uploads"));
            return Path.GetFullPath(path).StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
        }

        // Every collection that can point at an uploaded file
        private static readonly string[] Collections = ["dishes", "movies", "travel", "history", "memories", "users"];

        // Call after the document has been removed or changed. The file stays
        // while anything else (for example a history entry) still shows it.
        public static async Task DeleteIfUnusedAsync(IMongoDatabase database, string? path)
        {
            if (string.IsNullOrEmpty(path) || !Contains(path) || !File.Exists(path))
                return;

            // Users store "Photo", all other documents store "photo"
            var filter = Builders<BsonDocument>.Filter.Eq("photo", path)
                | Builders<BsonDocument>.Filter.Eq("Photo", path);

            foreach (var name in Collections)
            {
                if (await database.GetCollection<BsonDocument>(name).Find(filter).AnyAsync())
                    return;
            }

            File.Delete(path);
        }
    }
}
