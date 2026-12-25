using bitirme_projesi.Data;
using bitirme_projesi.Models;
using bitirme_projesi.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace bitirme_projesi.Controllers
{
    [ApiController]
    [Route("api/contact")]
    public class ContactController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly EmailSender _email;
        private readonly IConfiguration _config;

        public ContactController(AppDbContext context, EmailSender email, IConfiguration config)
        {
            _context = context;
            _email = email;
            _config = config;
        }

        [EnableRateLimiting("auth")]
        [HttpPost]
        public async Task<IActionResult> Send([FromBody] ContactRequest request)
        {
            if (request == null ||
                string.IsNullOrWhiteSpace(request.Name) ||
                string.IsNullOrWhiteSpace(request.Email) ||
                string.IsNullOrWhiteSpace(request.Message) ||
                request.Message.Trim().Length < 10)
            {
                return BadRequest(new { message = "Ad, e-posta ve en az 10 karakterlik mesaj gerekli." });
            }

            var item = new ContactMessage
            {
                Name = request.Name.Trim(),
                Email = request.Email.Trim().ToLowerInvariant(),
                Message = request.Message.Trim()
            };
            _context.ContactMessages.Add(item);
            await _context.SaveChangesAsync();

            var inbox = _config["Shop:ContactEmail"];
            if (!string.IsNullOrWhiteSpace(inbox))
            {
                await _email.SendAsync(
                    inbox,
                    "ÖZGÜN SHOP iletişim formu",
                    $"{item.Name} <{item.Email}>{Environment.NewLine}{Environment.NewLine}{item.Message}");
            }

            return Ok(new { message = "Mesajınız alındı." });
        }

        [Microsoft.AspNetCore.Authorization.Authorize(Roles = "Admin")]
        [HttpGet]
        public async Task<IActionResult> List()
        {
            var items = await _context.ContactMessages
                .OrderByDescending(x => x.CreatedAt)
                .Take(100)
                .Select(x => new { x.Id, x.Name, x.Email, x.Message, x.CreatedAt })
                .ToListAsync();
            return Ok(items);
        }
    }
}
