using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using bitirme_projesi.Auth;
using bitirme_projesi.Data;
using bitirme_projesi.Models;
using bitirme_projesi.Services;

namespace bitirme_projesi.Controllers
{
    [ApiController]
    [Route("api/auth")]
    public class AuthController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly PasswordService _passwords;
        private readonly JwtTokenService _tokens;
        private readonly IHostEnvironment _env;
        private readonly IConfiguration _config;
        private readonly EmailSender _email;
        private readonly RegisterChallengeService _challenges;

        public AuthController(
            AppDbContext context,
            PasswordService passwords,
            JwtTokenService tokens,
            IHostEnvironment env,
            IConfiguration config,
            EmailSender email,
            RegisterChallengeService challenges)
        {
            _context = context;
            _passwords = passwords;
            _tokens = tokens;
            _env = env;
            _config = config;
            _email = email;
            _challenges = challenges;
        }

        [EnableRateLimiting("auth")]
        [HttpGet("register-challenge")]
        public IActionResult RegisterChallenge()
        {
            var challenge = _challenges.Create();
            return Ok(new { challengeId = challenge.Id, question = challenge.Question });
        }

        [EnableRateLimiting("auth")]
        [HttpPost("register")]
        public IActionResult Register([FromBody] RegisterRequest request)
        {
            if (!string.IsNullOrWhiteSpace(request.Website))
                return BadRequest(new { message = "Kayıt doğrulanamadı." });

            if (!_challenges.Consume(request.ChallengeId, request.ChallengeAnswer))
                return BadRequest(new { message = "Doğrulama sorusu yanlış veya süresi doldu. Yeni soruyu çözün." });

            var error = ValidateRegister(request);
            if (error != null)
                return BadRequest(new { message = error });

            var email = NormalizeEmail(request.Email!);
            if (_context.Users.Any(u => u.Email != null && u.Email.ToLower() == email))
                return BadRequest(new { message = "Bu e-posta zaten kayıtlı." });

            var user = new User
            {
                Name = request.Name!.Trim(),
                Email = email,
                Role = "User",
                Password = _passwords.Hash(request.Password!)
            };

            _context.Users.Add(user);
            _context.SaveChanges();

            return Ok(AuthPayload(user, "Kayıt başarılı!"));
        }

        [EnableRateLimiting("auth")]
        [HttpPost("register-admin")]
        public IActionResult RegisterAdmin([FromBody] RegisterRequest request, [FromHeader(Name = "X-Admin-Setup")] string? setupKey)
        {
            if (_context.Users.Any(u => u.Role == "Admin"))
                return StatusCode(403, new { message = "Admin hesabı zaten var. Yeni admin bu uçtan oluşturulamaz." });

            var expected = _config["Jwt:AdminSetupKey"];
            if (string.IsNullOrWhiteSpace(expected) || setupKey != expected)
                return StatusCode(403, new { message = "Admin kurulumu için geçerli kurulum anahtarı gerekli." });

            var error = ValidateRegister(request);
            if (error != null)
                return BadRequest(new { message = error });

            var email = NormalizeEmail(request.Email!);
            if (_context.Users.Any(u => u.Email != null && u.Email.ToLower() == email))
                return BadRequest(new { message = "Bu e-posta zaten kayıtlı." });

            var admin = new User
            {
                Name = request.Name!.Trim(),
                Email = email,
                Role = "Admin",
                Password = _passwords.Hash(request.Password!)
            };

            _context.Users.Add(admin);
            _context.SaveChanges();

            return Ok(AuthPayload(admin, "Admin başarıyla oluşturuldu!"));
        }

        [EnableRateLimiting("auth")]
        [HttpPost("login")]
        public IActionResult Login([FromBody] LoginRequest loginRequest)
        {
            var email = NormalizeEmail(loginRequest.Email ?? "");
            var user = _context.Users.FirstOrDefault(u => u.Email != null && u.Email.ToLower() == email);

            if (user == null || string.IsNullOrEmpty(user.Password) || !_passwords.Verify(loginRequest.Password, user.Password))
                return Unauthorized(new { message = "Geçersiz e-posta veya şifre." });

            if (!_passwords.IsHashed(user.Password))
            {
                user.Password = _passwords.Hash(loginRequest.Password);
                _context.SaveChanges();
            }

            return Ok(AuthPayload(user, "Giriş başarılı!"));
        }

        [HttpPost("logout")]
        public IActionResult Logout()
        {
            Response.Cookies.Delete(AuthCookie.Name, AuthCookie.Create(Request, _config, DateTimeOffset.UnixEpoch));
            return Ok(new { message = "Çıkış yapıldı." });
        }

        [Authorize]
        [HttpGet("me")]
        public IActionResult Me()
        {
            var user = CurrentUserEntity();
            if (user == null)
                return Unauthorized();

            return Ok(new
            {
                userId = user.Id,
                name = user.Name,
                email = user.Email,
                role = user.Role,
                sellerRequested = user.SellerRequested
            });
        }

        [Authorize]
        [HttpPut("me")]
        public IActionResult UpdateMe([FromBody] UpdateProfileRequest request)
        {
            var user = CurrentUserEntity();
            if (user == null)
                return Unauthorized();

            if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length < 2)
                return BadRequest(new { message = "Ad en az 2 karakter olmalıdır." });

            user.Name = request.Name.Trim();
            _context.SaveChanges();
            return Ok(AuthPayload(user, "Profil güncellendi."));
        }

        [Authorize]
        [EnableRateLimiting("auth")]
        [HttpPost("change-password")]
        public IActionResult ChangePassword([FromBody] ChangePasswordRequest request)
        {
            var user = CurrentUserEntity();
            if (user == null)
                return Unauthorized();

            if (string.IsNullOrWhiteSpace(request.CurrentPassword) || string.IsNullOrWhiteSpace(user.Password) ||
                !_passwords.Verify(request.CurrentPassword, user.Password))
                return BadRequest(new { message = "Mevcut şifre hatalı." });

            if (!IsStrongPassword(request.NewPassword))
                return BadRequest(new { message = "Yeni şifre en az 8 karakter olmalıdır." });

            user.Password = _passwords.Hash(request.NewPassword!);
            _context.SaveChanges();
            return Ok(new { message = "Şifre güncellendi." });
        }

        [EnableRateLimiting("auth")]
        [HttpPost("forgot-password")]
        public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordRequest request)
        {
            var email = NormalizeEmail(request.Email ?? "");
            var user = _context.Users.FirstOrDefault(u => u.Email != null && u.Email.ToLower() == email);
            var message = "Eğer hesap varsa sıfırlama bağlantısı e-posta adresine gönderildi.";

            if (user == null)
                return Ok(new { message });

            var token = Convert.ToHexString(Guid.NewGuid().ToByteArray());
            user.PasswordResetToken = _passwords.Hash(token);
            user.PasswordResetExpires = DateTime.UtcNow.AddMinutes(30);
            _context.SaveChanges();

            var publicUrl = (_config["Shop:PublicUrl"] ?? "http://localhost:5173").TrimEnd('/');
            var link = $"{publicUrl}/reset-password?email={Uri.EscapeDataString(email)}&token={Uri.EscapeDataString(token)}";
            var sent = await _email.SendAsync(
                email,
                "ÖZGÜN SHOP şifre sıfırlama",
                $"Şifrenizi sıfırlamak için bu bağlantıyı 30 dakika içinde kullanın:{Environment.NewLine}{link}");

            if (!sent)
                return StatusCode(503, new { message = "Sıfırlama e-postası gönderilemedi. Lütfen daha sonra deneyin." });

            if (_env.IsDevelopment() && _email.UsesPickup)
                return Ok(new { message = "Sıfırlama bağlantısı yerel e-posta kutusuna yazıldı.", resetToken = token });

            return Ok(new { message });
        }

        [EnableRateLimiting("auth")]
        [HttpPost("reset-password")]
        public IActionResult ResetPassword([FromBody] ResetPasswordRequest request)
        {
            var email = NormalizeEmail(request.Email ?? "");
            var user = _context.Users.FirstOrDefault(u => u.Email != null && u.Email.ToLower() == email);

            if (user == null ||
                string.IsNullOrWhiteSpace(user.PasswordResetToken) ||
                user.PasswordResetExpires == null ||
                user.PasswordResetExpires < DateTime.UtcNow ||
                string.IsNullOrWhiteSpace(request.Token) ||
                !_passwords.Verify(request.Token, user.PasswordResetToken))
                return BadRequest(new { message = "Sıfırlama kodu geçersiz veya süresi dolmuş." });

            if (!IsStrongPassword(request.NewPassword))
                return BadRequest(new { message = "Yeni şifre en az 8 karakter olmalıdır." });

            user.Password = _passwords.Hash(request.NewPassword!);
            user.PasswordResetToken = null;
            user.PasswordResetExpires = null;
            _context.SaveChanges();
            return Ok(new { message = "Şifre sıfırlandı. Giriş yapabilirsiniz." });
        }

        [Authorize]
        [HttpPost("seller-request")]
        public IActionResult RequestSeller()
        {
            var user = CurrentUserEntity();
            if (user == null)
                return Unauthorized();

            if (user.Role is "Admin" or "Satıcı")
                return BadRequest(new { message = "Bu hesap zaten satıcı veya admin." });

            user.SellerRequested = true;
            _context.SaveChanges();
            return Ok(new { message = "Satıcı başvurunuz alındı. Admin onayı bekleniyor." });
        }

        [Authorize(Roles = "Admin")]
        [HttpGet("seller-requests")]
        public IActionResult SellerRequests()
        {
            var users = _context.Users
                .Where(u => u.SellerRequested && u.Role == "User")
                .Select(u => new { u.Id, u.Name, u.Email })
                .ToList();
            return Ok(users);
        }

        [Authorize(Roles = "Admin")]
        [HttpPost("seller-requests/{id}/approve")]
        public IActionResult ApproveSeller(int id)
        {
            var user = _context.Users.Find(id);
            if (user == null)
                return NotFound(new { message = "Kullanıcı bulunamadı." });

            user.Role = "Satıcı";
            user.SellerRequested = false;
            _context.SaveChanges();
            return Ok(new { message = "Satıcı başvurusu onaylandı." });
        }

        [Authorize(Roles = "Admin")]
        [HttpPost("seller-requests/{id}/reject")]
        public IActionResult RejectSeller(int id)
        {
            var user = _context.Users.Find(id);
            if (user == null)
                return NotFound(new { message = "Kullanıcı bulunamadı." });

            user.SellerRequested = false;
            _context.SaveChanges();
            return Ok(new { message = "Satıcı başvurusu reddedildi." });
        }

        [Authorize(Roles = "Admin")]
        [HttpGet("users")]
        public IActionResult GetAllUsers()
        {
            var users = _context.Users
                .Select(u => new
                {
                    u.Id,
                    u.Name,
                    u.Email,
                    u.Role,
                    u.SellerRequested
                })
                .ToList();

            return Ok(users);
        }

        private User? CurrentUserEntity()
        {
            var id = CurrentUser.GetUserId(User);
            return id == null ? null : _context.Users.Find(id.Value);
        }

        private object AuthPayload(User user, string message)
        {
            var token = _tokens.CreateToken(user);
            Response.Cookies.Append(
                AuthCookie.Name,
                token,
                AuthCookie.Create(Request, _config, DateTimeOffset.UtcNow.AddHours(8)));

            return new
            {
                message,
                userId = user.Id,
                name = user.Name,
                email = user.Email,
                role = user.Role,
                token
            };
        }

        private static string? ValidateRegister(RegisterRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length < 2)
                return "Ad en az 2 karakter olmalıdır.";
            if (string.IsNullOrWhiteSpace(request.Email) || !request.Email.Contains('@'))
                return "Geçerli bir e-posta girin.";
            if (!IsStrongPassword(request.Password))
                return "Şifre en az 8 karakter olmalıdır.";
            return null;
        }

        private static bool IsStrongPassword(string? password) =>
            !string.IsNullOrWhiteSpace(password) && password.Length >= 8;

        private static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();
    }
}
