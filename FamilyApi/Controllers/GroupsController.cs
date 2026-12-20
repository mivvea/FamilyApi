using FamilyApi.DataModels;
using FamilyApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Bson;
using MongoDB.Driver;

namespace FamilyApi.Controllers
{
    public record GroupNameRequest(string Name);
    public record GroupCreateRequest(string Name, string? Anniversary);
    public record AnniversaryRequest(string? Anniversary);
    public record GroupEditRequest(string Name, string? Anniversary);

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
            // The website asks for this every half minute while it is open, which is what "online" means
            var now = DateTime.UtcNow;
            await _users.UpdateOneAsync(u => u.Id == me.Id, Builders<User>.Update.Set(u => u.LastSeenAt, now));

            var byId = users.ToDictionary(u => u.Id!);
            // Birthday and whether an email is saved help group members greet each other. The address itself stays private.
            object Person(string id)
            {
                byId.TryGetValue(id, out var user);
                DateTime? seen = id == me.Id ? now : user?.LastSeenAt == null ? null : DateTime.SpecifyKind(user.LastSeenAt.Value, DateTimeKind.Utc);
                return new { id, name = user?.Name ?? "Unknown", photo = user?.Photo, birthday = user?.Birthday, hasEmail = !string.IsNullOrWhiteSpace(user?.Email), lastSeen = seen };
            }

            return Ok(new
            {
                me = me.Id,
                groups = mine.Select(g => new
                {
                    id = g.Id,
                    name = g.Name,
                    anniversary = g.EffectiveAnniversary,
                    members = g.MemberIds.Select(Person),
                    requests = g.RequestIds.Select(Person)
                }),
                pending = pending.Select(g => new { id = g.Id, name = g.Name })
            });
        }

        [HttpPost]
        public async Task<IActionResult> Create([FromBody] GroupCreateRequest request)
        {
            var me = await _access.CurrentUserAsync(User);
            if (me?.Id == null)
                return Unauthorized();

            var name = request.Name.Trim();
            if (name.Length is 0 or > 40)
                return BadRequest("Use a family name of 1 to 40 characters.");
            if (await _groups.Find(Filter.AnyEq(g => g.MemberIds, me.Id)).AnyAsync())
                return BadRequest("You are already in a family. Leave it first.");

            // Blank means the group starts today
            var anniversary = string.IsNullOrWhiteSpace(request.Anniversary) ? DateTime.UtcNow.ToString(DateRules.Format) : request.Anniversary.Trim();
            if (!DateRules.IsValidPast(anniversary))
                return BadRequest("The start date must be a past date like 2020-05-31.");

            var key = name.ToLowerInvariant();
            if (await _groups.Find(g => g.NameKey == key).AnyAsync())
                return BadRequest("A family with this name already exists.");

            await _groups.InsertOneAsync(new FamilyGroup { Name = name, NameKey = key, MemberIds = [me.Id], CreatedAt = DateTime.UtcNow, Anniversary = anniversary });
            return Ok();
        }

        // Rename the family and change its start date in one go
        [HttpPut("{id}")]
        public async Task<IActionResult> Edit(string id, [FromBody] GroupEditRequest request)
        {
            var me = await _access.CurrentUserAsync(User);
            if (me?.Id == null)
                return Unauthorized();
            if (!ObjectId.TryParse(id, out _))
                return NotFound();

            var name = request.Name.Trim();
            if (name.Length is 0 or > 40)
                return BadRequest("Use a family name of 1 to 40 characters.");

            var anniversary = string.IsNullOrWhiteSpace(request.Anniversary) ? null : request.Anniversary.Trim();
            if (anniversary != null && !DateRules.IsValidPast(anniversary))
                return BadRequest("The date must be in the past, like 2020-05-31.");

            var key = name.ToLowerInvariant();
            if (await _groups.Find(g => g.NameKey == key && g.Id != id).AnyAsync())
                return BadRequest("A family with this name already exists.");

            var result = await _groups.UpdateOneAsync(
                Filter.Eq(g => g.Id, id) & Filter.AnyEq(g => g.MemberIds, me.Id),
                Update.Set(g => g.Name, name).Set(g => g.NameKey, key).Set(g => g.Anniversary, anniversary));

            return result.MatchedCount == 0 ? NotFound() : Ok();
        }

        // Any member can correct the date. Blank goes back to the day the group was made.
        [HttpPut("{id}/anniversary")]
        public async Task<IActionResult> SetAnniversary(string id, [FromBody] AnniversaryRequest request)
        {
            var me = await _access.CurrentUserAsync(User);
            if (me?.Id == null)
                return Unauthorized();
            if (!ObjectId.TryParse(id, out _))
                return NotFound();

            var value = string.IsNullOrWhiteSpace(request.Anniversary) ? null : request.Anniversary.Trim();
            if (value != null && !DateRules.IsValidPast(value))
                return BadRequest("The date must be in the past, like 2020-05-31.");

            var result = await _groups.UpdateOneAsync(
                Filter.Eq(g => g.Id, id) & Filter.AnyEq(g => g.MemberIds, me.Id),
                Update.Set(g => g.Anniversary, value));

            return result.MatchedCount == 0 ? NotFound() : Ok();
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
                return NotFound("No family has that name.");
            if (group.MemberIds.Contains(me.Id))
                return BadRequest("You are already in this family.");
            // One family per person
            if (await _groups.Find(Filter.AnyEq(g => g.MemberIds, me.Id)).AnyAsync())
                return BadRequest("You are already in a family. Leave it first.");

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

            // Someone who joined another family in the meantime can't be added to a second one
            if (await _groups.Find(Filter.AnyEq(g => g.MemberIds, userId)).AnyAsync())
            {
                await _groups.UpdateOneAsync(Filter.Eq(g => g.Id, id), Update.Pull(g => g.RequestIds, userId));
                return BadRequest("That person is already in another family.");
            }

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
