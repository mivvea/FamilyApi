using FamilyApi.DataModels;
using MongoDB.Bson;
using MongoDB.Driver;

namespace FamilyApi.Services
{
    public class UserService
    {
        private readonly IMongoCollection<User> _users;

        private readonly IMongoDatabase _database;

        public UserService(IMongoDatabase database)
        {
            _database = database;
            _users = database.GetCollection<User>("users");
        }

        public async Task<User?> UpdateUserAsync(string existingName, UserRequest userRequest)
        {
            var existingUser = await _users.Find(u => u.Name == existingName).FirstOrDefaultAsync();
            var filter = Builders<User>.Filter.Eq(x => x.Id, existingUser.Id);
            var newName = string.IsNullOrWhiteSpace(userRequest.Name) ? existingName : userRequest.Name;
            // Two users with one name would see each other's items
            if (newName != existingName && await _users.Find(u => u.Name == newName).AnyAsync())
                return null;
            if (!string.IsNullOrWhiteSpace(userRequest.Password))
            {
                var hashedPassword = BCrypt.Net.BCrypt.HashPassword(userRequest.Password);
                if (hashedPassword != existingUser.PasswordHash)
                {
                    existingUser.PasswordHash = hashedPassword;
                }
            }
            var oldPhoto = existingUser.Photo;
            if (userRequest.Photo != existingUser.Photo) 
            {
                existingUser.Photo = userRequest.Photo;
            }
            existingUser.Name = newName;
            existingUser.DarkMode = userRequest.DarkMode ?? existingUser.DarkMode;
            existingUser.Background = userRequest.Background ?? existingUser.Background;
            existingUser.Color = userRequest.Color ?? existingUser.Color;
            existingUser.Email = Clearable(userRequest.Email, existingUser.Email);
            existingUser.Birthday = Clearable(userRequest.Birthday, existingUser.Birthday);
            existingUser.StoryTheme = Clearable(userRequest.StoryTheme, existingUser.StoryTheme);
            await _users.ReplaceOneAsync(filter, existingUser);
            if (oldPhoto != existingUser.Photo)
                await UploadStore.DeleteIfUnusedAsync(_database, oldPhoto);
            if (newName != existingName)
            {
                // Items remember their author by name, so rename those too
                foreach (var collection in new[] { "dishes", "movies", "travel", "history", "memories" })
                {
                    await _database.GetCollection<BsonDocument>(collection).UpdateManyAsync(
                        Builders<BsonDocument>.Filter.Eq("addedBy", existingName),
                        Builders<BsonDocument>.Update.Set("addedBy", newName));
                }
            }
            return existingUser;
        }

        // Null keeps the old value, blank removes it
        private static string? Clearable(string? requested, string? current) =>
            requested == null ? current : string.IsNullOrWhiteSpace(requested) ? null : requested.Trim();

        public async Task<User?> CreateUserAsync(string name, string password)
        {
            var existingUser = await _users.Find(u => u.Name == name).FirstOrDefaultAsync();
            if (existingUser != null)
            {
                return null;
            }

            var hashedPassword = BCrypt.Net.BCrypt.HashPassword(password);

            var newUser = new User
            {
                Name = name,
                PasswordHash = hashedPassword
            };

            await _users.InsertOneAsync(newUser);
            return newUser;
        }

        public async Task<User?> ValidateUserCredentialsAsync(string name, string password)
        {
            var user = await _users.Find(u => u.Name == name).FirstOrDefaultAsync();
            if (user == null || !BCrypt.Net.BCrypt.Verify(password, user.PasswordHash))
                return null;

            return user;
        }
        public List<dynamic> GetUsersWithNameAndPhoto(List<string> ids)
        {
            var projection = Builders<User>.Projection.Include(u => u.Name).Include(u => u.Photo).Include(u=> u.Background).Include(u=> u.DarkMode).Include(u=> u.Color).Include(u => u.Birthday);
            var users = _users.Find(Builders<User>.Filter.In(u => u.Id, ids)).Project<dynamic>(projection).ToList();
            return users;
        }

    }
}
