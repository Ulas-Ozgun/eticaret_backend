using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using bitirme_projesi.Auth;
using bitirme_projesi.Data;
using bitirme_projesi.Models;
using bitirme_projesi.Services;
using Microsoft.EntityFrameworkCore;

namespace bitirme_projesi.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class ReviewController : ControllerBase
    {
        private readonly AppDbContext _context;

        public ReviewController(AppDbContext context)
        {
            _context = context;
        }

        [Authorize]
        [HttpPost]
        public IActionResult AddReview([FromBody] Review review)
        {
            var currentId = CurrentUser.GetUserId(User);
            if (currentId == null)
                return Unauthorized();

            review.UserId = currentId.Value;

            if (review.ProductId <= 0 || string.IsNullOrWhiteSpace(review.Comment) || review.Rating is < 1 or > 5)
                return BadRequest(new { message = "Yorum, puan ve ürün zorunludur." });

            var product = _context.Products.FirstOrDefault(p => p.Id == review.ProductId);
            if (product == null || !product.IsApproved)
                return BadRequest(new { message = "Ürün bulunamadı." });

            var purchased = _context.Orders.Any(o =>
                o.UserId == currentId.Value &&
                o.ProductId == review.ProductId &&
                o.Status != OrderStatuses.Cancelled);

            if (!purchased)
                return BadRequest(new { message = "Yorum için ürünü satın almış olmalısınız." });

            if (_context.Reviews.Any(r => r.UserId == currentId.Value && r.ProductId == review.ProductId))
                return BadRequest(new { message = "Bu ürüne zaten yorum yaptınız." });

            review.CreatedAt = DateTime.UtcNow;
            review.Comment = review.Comment.Trim();
            _context.Reviews.Add(review);
            _context.SaveChanges();

            return Ok(new { message = "Yorum başarıyla eklendi!" });
        }

        [HttpGet("{productId}")]
        public IActionResult GetReviews(int productId)
        {
            var reviews = _context.Reviews
                .Where(r => r.ProductId == productId)
                .OrderByDescending(r => r.CreatedAt)
                .Select(r => new
                {
                    r.Id,
                    r.ProductId,
                    r.UserId,
                    r.Comment,
                    r.Rating,
                    r.CreatedAt,
                    UserName = _context.Users.Where(u => u.Id == r.UserId).Select(u => u.Name).FirstOrDefault()
                })
                .ToList();

            return Ok(reviews);
        }

        [Authorize(Roles = "Admin")]
        [HttpGet("all")]
        public IActionResult GetAllReviews()
        {
            var reviews = _context.Reviews
                .OrderByDescending(r => r.CreatedAt)
                .Select(r => new
                {
                    r.Id,
                    r.ProductId,
                    ProductName = _context.Products.Where(p => p.Id == r.ProductId).Select(p => p.Name).FirstOrDefault(),
                    r.UserId,
                    UserName = _context.Users.Where(u => u.Id == r.UserId).Select(u => u.Name).FirstOrDefault(),
                    r.Comment,
                    r.Rating,
                    r.CreatedAt
                })
                .Take(200)
                .ToList();

            return Ok(reviews);
        }

        [Authorize]
        [HttpDelete("{id}")]
        public IActionResult DeleteReview(int id)
        {
            var currentId = CurrentUser.GetUserId(User);
            var review = _context.Reviews.FirstOrDefault(r => r.Id == id);
            if (review == null)
                return NotFound(new { message = "Yorum bulunamadı." });

            if (review.UserId != currentId && !CurrentUser.IsAdmin(User))
                return StatusCode(403, new { message = "Bu yorumu silme yetkiniz yok." });

            _context.Reviews.Remove(review);
            _context.SaveChanges();

            return Ok(new { message = "Yorum başarıyla silindi!" });
        }
    }
}
