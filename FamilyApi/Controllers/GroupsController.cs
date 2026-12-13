using FamilyApi.DataModels;
using FamilyApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Bson;
using MongoDB.Driver;

namespace FamilyApi.Controllers
{
    public record GroupNameRequest(string Name);

    [ApiController]
    [Route("[controller]")]
    [Authorize]
    public class GroupsController(IMongoDatabase database) : ControllerBase
    {
        private readonly IMongoCollection<FamilyGroup> _groups = database.GetCollection<FamilyGroup>("groups");
        private readonly IMongoCollection<User> _users = database.GetCollection<User>("users");
        private readonly GroupAccess _access = new(database);

        private static FilterDefinitionBuilder<FamilyGroup> Filter => Builders<FamilyGroup>.Filter;
        private static UpdateDefinitionBuilder<FamilyGroup> Update => Builders<FamilyGroup>.Update;

        // My groups (with people waiting to join) and the groups I asked to join
        [HttpGet]
        public async Task<IActionResult> Get()
        {
            var me = await _access.CurrentUserAsync(User);
            if (me?.Id == null)
                return Unauthorized();

            var mine = await _groups.Find(Filter.AnyEq(g => g.MemberIds, me.Id)).ToListAsync();
            var pending = await _groups.Find(Filter.AnyEq(g => g.RequestIds, me.Id)).ToListAsync();

            var ids = mine.SelectMany(g => g.MemberIds.Concat(g.RequestIds)).Distinct().ToList();
            var users = await _users.Find(Builders<User>.Filter.In(u => u.Id, ids)).ToListAsync();
            var names = users.ToDictionary(u => u.Id!, u => u.Name);
            object Person(string id) => new { id, name = names.GetValueOrDefault(id, "Unknown") };

            return Ok(new
            {
                me = me.Id,
                groups = mine.Select(g => new
                {
                    id = g.Id,
                    name = g.Name,
                    members = g.MemberIds.Select(Person),
                    requests = g.RequestIds.Select(Person)
                }),
                pending = pending.Select(g => new { id = g.Id, name = g.Name })
            });
        }

        [HttpPost]
        public async Task<IActionResult> Create([FromBody] GroupNameRequest request)
        {
            var me = await _access.CurrentUserAsync(User);
            if (me?.Id == null)
                return Unauthorized();

            var name = request.Name.Trim();
            if (name.Length is 0 or > 40)
                return BadRequest("Use a group name of 1 to 40 characters.");

            var key = name.ToLowerInvariant();
            if (await _groups.Find(g => g.NameKey == key).AnyAsync())
                return BadRequest("A group with this name already exists.");

            await _groups.InsertOneAsync(new FamilyGroup { Name = name, NameKey = key, MemberIds = [me.Id] });
            return Ok();
        }

        [HttpPost("join")]
        public async Task<IActionResult> Join([FromBody] GroupNameRequest request)
        {
            var me = await _access.CurrentUserAsync(User);
            if (me?.Id == null)
                return Unauthorized();

            var key = request.Name.Trim().ToLowerInvariant();
            var group = await _groups.Find(g => g.NameKey == key).FirstOrDefaultAsync();
            if (group == null)
                return NotFound("No group has that name.");
            if (group.MemberIds.Contains(me.Id))
                return BadRequest("You are already in this group.");

            await _groups.UpdateOneAsync(Filter.Eq(g => g.Id, group.Id), Update.AddToSet(g => g.RequestIds, me.Id));
            return Ok();
        }

        // Only a member of the group can let someone in
        [HttpPost("{id}/requests/{userId}/approve")]
        public async Task<IActionResult> Approve(string id, string userId)
        {
            var me = await _access.CurrentUserAsync(User);
            if (me?.Id == null)
                return Unauthorized();
            if (!ObjectId.TryParse(id, out _))
                return NotFound();

            var filter = Filter.Eq(g => g.Id, id)
                & Filter.AnyEq(g => g.MemberIds, me.Id)
                & Filter.AnyEq(g => g.RequestIds, userId);
            var result = await _groups.UpdateOneAsync(filter,
                Update.Pull(g => g.RequestIds, userId).AddToSet(g => g.MemberIds, userId));

            return result.MatchedCount == 0 ? NotFound("That request no longer exists.") : Ok();
        }

        // A member declines a request, or the person who asked cancels it
        [HttpDelete("{id}/requests/{userId}")]
        public async Task<IActionResult> Decline(string id, string userId)
        {
            var me = await _access.CurrentUserAsync(User);
            if (me?.Id == null)
                return Unauthorized();
            if (!ObjectId.TryParse(id, out _))
                return NotFound();

            var filter = Filter.Eq(g => g.Id, id);
            if (userId != me.Id)
                filter &= Filter.AnyEq(g => g.MemberIds, me.Id);

            var result = await _groups.UpdateOneAsync(filter, Update.Pull(g => g.RequestIds, userId));
            return result.MatchedCount == 0 ? NotFound() : Ok();
        }

        [HttpPost("{id}/leave")]
        public async Task<IActionResult> Leave(string id)
        {
            var me = await _access.CurrentUserAsync(User);
            if (me?.Id == null)
                return Unauthorized();
            if (!ObjectId.TryParse(id, out _))
                return NotFound();

            await _groups.UpdateOneAsync(Filter.Eq(g => g.Id, id), Update.Pull(g => g.MemberIds, me.Id));
            await _groups.DeleteOneAsync(Filter.Eq(g => g.Id, id) & Filter.Size(g => g.MemberIds, 0));
            return Ok();
        }
    }
}
