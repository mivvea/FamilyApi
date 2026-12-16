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
            if (!GreetingMessages.IsKnown(kind))
                return BadRequest("Kind must be christmas or birthday.");

            var me = await new GroupAccess(database).CurrentUserAsync(User);
            if (me == null)
                return Unauthorized();
            if (string.IsNullOrWhiteSpace(me.Email))
                return BadRequest("Add your email in your profile first.");
            if (!mail.IsConfigured)
                return BadRequest("The server has no mail settings yet.");

            try
            {
                var (subject, html) = GreetingMessages.Build(kind, me, DateTime.UtcNow.Year, _settings.SiteUrl);
                await mail.SendAsync(me.Email, subject, html);
                return Ok(new { Message = $"Sent to {me.Email}" });
            }
            catch (Exception ex)
            {
                return StatusCode(502, $"Couldn't send the email. {ex.Message}");
            }
        }
    }
}
