using FamilyApi.DataModels;
using FamilyApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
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
        public async Task<IActionResult> Test([FromQuery] string kind = GreetingMessages.Christmas)
        {
            var access = new GroupAccess(database);
            var me = await access.CurrentUserAsync(User);
            if (me == null)
                return Unauthorized();

            return await SendAsync(access, me, kind);
        }

        // Sends a greeting to someone who shares a group with the signed-in user
        [Authorize]
        [HttpPost("send")]
        public async Task<IActionResult> Send([FromQuery] string userId, [FromQuery] string kind)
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

            return await SendAsync(access, recipient, kind);
        }

        private async Task<IActionResult> SendAsync(GroupAccess access, User recipient, string kind)
        {
            if (!GreetingMessages.IsKnown(kind))
                return BadRequest("Kind must be christmas or birthday.");
            if (string.IsNullOrWhiteSpace(recipient.Email))
                return BadRequest($"{recipient.Name} hasn't added an email address yet.");
            if (!mail.IsConfigured)
                return BadRequest("The server has no mail settings yet.");

            try
            {
                var (subject, html) = GreetingMessages.Build(kind, recipient, DateTime.UtcNow.Year, _settings.SiteUrl, await access.SignatureAsync(recipient));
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
