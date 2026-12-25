using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using bitirme_projesi.Data;
using bitirme_projesi.Models;
using bitirme_projesi.Services;

namespace bitirme_projesi.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = "Admin")]
    public class UserController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly PasswordService _passwords;

        public UserController(AppDbContext context, PasswordService passwords)
        {
            _context = context;
            _passwords = passwords;
        }

        [HttpGet]
        public IActionResult GetUsers()
        {
            var users = _context.Users
                .Select(u => new
                {
                    u.Id,
                    u.Name,
                    u.Email,
                    u.Role
                })
                .ToList();

            return Ok(users);
        }

        [HttpPost]
        public IActionResult AddUser(RegisterRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password))
                return BadRequest(new { message = "E-posta ve şifre zorunludur." });

            if (request.Password.Length < 8)
                return BadRequest(new { message = "Şifre en az 8 karakter olmalıdır." });

            var email = request.Email.Trim().ToLowerInvariant();
            if (_context.Users.Any(u => u.Email != null && u.Email.ToLower() == email))
                return BadRequest(new { message = "Bu e-posta zaten kayıtlı." });

            var user = new User
            {
                Name = string.IsNullOrWhiteSpace(request.Name) ? "Kullanıcı" : request.Name.Trim(),
                Email = email,
                Role = "User",
                Password = _passwords.Hash(request.Password)
            };

            _context.Users.Add(user);
            _context.SaveChanges();

            return Ok(new { user.Id, user.Name, user.Email, user.Role });
        }
    }
}
