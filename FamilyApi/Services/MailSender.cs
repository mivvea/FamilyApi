using Microsoft.Extensions.Options;
using System.Net;
using System.Net.Mail;

namespace FamilyApi.Services
{
    public class MailSender(IOptions<MailSettings> options)
    {
        private readonly MailSettings _settings = options.Value;

        public bool IsConfigured => !string.IsNullOrWhiteSpace(_settings.Host) && !string.IsNullOrWhiteSpace(_settings.From);

        public async Task SendAsync(string to, string subject, string html)
        {
            if (!IsConfigured)
                throw new InvalidOperationException("Mail is not set up. Set Mail:Host and Mail:From.");

            using var message = new MailMessage
            {
                From = new MailAddress(_settings.From!, _settings.FromName),
                Subject = subject,
                Body = html,
                IsBodyHtml = true,
                SubjectEncoding = System.Text.Encoding.UTF8,
                BodyEncoding = System.Text.Encoding.UTF8
            };
            message.To.Add(to);

            using var client = new SmtpClient(_settings.Host, _settings.Port) { EnableSsl = _settings.EnableSsl };
            if (!string.IsNullOrEmpty(_settings.User))
                client.Credentials = new NetworkCredential(_settings.User, _settings.Password);

            await client.SendMailAsync(message);
        }
    }
}
