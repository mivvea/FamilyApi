using FamilyApi.DataModels;
using FamilyApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;
using System.Security.Cryptography;
using System.Text;

namespace FamilyApi.Controllers
{
    [ApiController]
    [Route("[controller]")]
    public class GreetingsController(
        HolidayGreetingService greetings,
        MailSender mail,
        IOptions<MailSettings> options,
        IMongoDatabase database) : ControllerBase
    {
        private readonly MailSettings _settings = options.Value;

        // For an outside scheduler (like cron-job.org) when the host puts the app to sleep:
        // GET /Greetings/run?key=... once a day, or every hour
        [AllowAnonymous]
        [HttpGet("run")]
        public async Task<IActionResult> Run([FromQuery] string? key)
        {
            if (string.IsNullOrEmpty(_settings.RunKey)
                || !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(key ?? ""), Encoding.UTF8.GetBytes(_settings.RunKey)))
                return NotFound();

            return Ok(new { Sent = await greetings.RunOnceAsync(DateTimeOffset.UtcNow) });
        }

        // Sends the signed-in user a sample, to check the mail settings and the look
        [Authorize]
        [HttpPost("test")]
        public async Task<IActionResult> Test([FromQuery] string kind = GreetingMessages.Christmas, [FromQuery] string? groupId = null, [FromQuery] string? note = null)
        {
            var access = new GroupAccess(database);
            var me = await access.CurrentUserAsync(User);
            if (me?.Id == null)
                return Unauthorized();

            return await SendAsync(me, me, kind, await FindGroupAsync(kind, groupId, me.Id, me.Id), note);
        }

        // Sends a greeting to someone who shares a group with the signed-in user, signed with the sender's name
        [Authorize]
        [HttpPost("send")]
        public async Task<IActionResult> Send([FromQuery] string userId, [FromQuery] string kind, [FromQuery] string? groupId = null, [FromQuery] string? note = null)
        {
            var access = new GroupAccess(database);
            var me = await access.CurrentUserAsync(User);
            if (me?.Id == null)
                return Unauthorized();

            if (!(await access.VisibleIdsAsync(me.Id)).Contains(userId))
                return NotFound("That person isn't in one of your groups.");

            var recipient = await database.GetCollection<User>("users").Find(u => u.Id == userId).FirstOrDefaultAsync();
            if (recipient == null)
                return NotFound("That person isn't in one of your groups.");

            var group = await FindGroupAsync(kind, groupId, me.Id, userId);
            if (kind == GreetingMessages.Anniversary && group == null)
                return BadRequest("Pick a group that you both are in.");

            return await SendAsync(me, recipient, kind, group, note);
        }

        // An anniversary belongs to a group that has both people in it
        private async Task<FamilyGroup?> FindGroupAsync(string kind, string? groupId, string senderId, string recipientId)
        {
            if (kind != GreetingMessages.Anniversary)
                return null;

            if (!string.IsNullOrEmpty(groupId) && !ObjectId.TryParse(groupId, out _))
                return null;

            var filter = Builders<FamilyGroup>.Filter;
            var both = filter.AnyEq(g => g.MemberIds, senderId) & filter.AnyEq(g => g.MemberIds, recipientId);
            if (!string.IsNullOrEmpty(groupId))
                both &= filter.Eq(g => g.Id, groupId);

            return await database.GetCollection<FamilyGroup>("groups").Find(both).FirstOrDefaultAsync();
        }

        private async Task<IActionResult> SendAsync(User sender, User recipient, string kind, FamilyGroup? group, string? note)
        {
            if (note?.Length > 300)
                return BadRequest("Keep the note under 300 characters.");
            if (!GreetingMessages.IsKnown(kind))
                return BadRequest("Kind must be christmas, birthday or anniversary.");
            if (string.IsNullOrWhiteSpace(recipient.Email))
                return BadRequest($"{recipient.Name} hasn't added an email address yet.");
            if (!mail.IsConfigured)
                return BadRequest("The server has no mail settings yet.");

            try
            {
                var (subject, html) = GreetingMessages.Build(kind, recipient, DateTime.UtcNow.Year, _settings.SiteUrl, sender.Name, group, note);
                await mail.SendAsync(recipient.Email, subject, html);
                return Ok(new { Message = $"Sent to {recipient.Name}" });
            }
            catch (Exception ex)
            {
                return StatusCode(502, $"Couldn't send the email. {ex.Message}");
            }
        }
    }
}
