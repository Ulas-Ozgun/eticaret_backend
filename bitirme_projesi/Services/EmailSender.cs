using System.Net;
using System.Net.Mail;

namespace bitirme_projesi.Services
{
    public class EmailSender
    {
        private readonly IConfiguration _config;
        private readonly ILogger<EmailSender> _logger;

        public EmailSender(IConfiguration config, ILogger<EmailSender> logger)
        {
            _config = config;
            _logger = logger;
        }

        public bool UsesPickup => string.IsNullOrWhiteSpace(_config["Smtp:Host"]);

        public string PickupDirectory
        {
            get
            {
                var configured = _config["Smtp:PickupDirectory"];
                if (!string.IsNullOrWhiteSpace(configured))
                    return configured;

                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                    "OzgunShopMail");
            }
        }

        public async Task<bool> SendAsync(string to, string subject, string body)
        {
            if (string.IsNullOrWhiteSpace(to))
                return false;

            try
            {
                if (!UsesPickup)
                {
                    var port = _config.GetValue("Smtp:Port", 587);
                    var from = _config["Smtp:From"] ?? "noreply@ozgunshop.local";
                    using var client = new SmtpClient(_config["Smtp:Host"], port)
                    {
                        EnableSsl = _config.GetValue("Smtp:EnableSsl", true)
                    };

                    var user = _config["Smtp:User"];
                    if (!string.IsNullOrWhiteSpace(user))
                    {
                        client.Credentials = new NetworkCredential(user, _config["Smtp:Password"]);
                    }

                    using var message = new MailMessage(from, to, subject, body);
                    await client.SendMailAsync(message);
                    return true;
                }

                Directory.CreateDirectory(PickupDirectory);
                var path = Path.Combine(
                    PickupDirectory,
                    $"{DateTime.UtcNow:yyyyMMddHHmmssfff}-{Guid.NewGuid():N}.txt");
                await File.WriteAllTextAsync(path, $"To: {to}{Environment.NewLine}Subject: {subject}{Environment.NewLine}{Environment.NewLine}{body}");
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "E-posta gönderilemedi.");
                return false;
            }
        }
    }
}
