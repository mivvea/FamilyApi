using FamilyApi.DataModels;
using MongoDB.Bson;
using MongoDB.Driver;
using System.Security.Claims;

namespace FamilyApi.Services
{
    // Decides who can see whose items: yourself and everyone who shares a group with you.
    public class GroupAccess(IMongoDatabase database)
    {
        private readonly IMongoCollection<User> _users = database.GetCollection<User>("users");
        private readonly IMongoCollection<FamilyGroup> _groups = database.GetCollection<FamilyGroup>("groups");

        // Looked up by id, so it stays correct after a user renames themselves
        public async Task<User?> CurrentUserAsync(ClaimsPrincipal principal)
        {
            var id = principal.FindFirst("user_id")?.Value;
            if (!ObjectId.TryParse(id, out _))
                return null;

            return await _users.Find(u => u.Id == id).FirstOrDefaultAsync();
        }

        public async Task<List<string>> VisibleIdsAsync(string userId)
        {
            var filter = Builders<FamilyGroup>.Filter.AnyEq(g => g.MemberIds, userId);
            var groups = await _groups.Find(filter).ToListAsync();
            return groups.SelectMany(g => g.MemberIds).Append(userId).Distinct().ToList();
        }

        public async Task<List<string>> VisibleNamesAsync(ClaimsPrincipal principal)
        {
            var me = await CurrentUserAsync(principal);
            if (me?.Id == null)
                return [];

            var ids = await VisibleIdsAsync(me.Id);
            var users = await _users.Find(Builders<User>.Filter.In(u => u.Id, ids)).ToListAsync();
            return users.Select(u => u.Name).ToList();
        }
    }
}
