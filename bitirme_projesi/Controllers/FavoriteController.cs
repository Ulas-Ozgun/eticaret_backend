using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using bitirme_projesi.Auth;
using bitirme_projesi.Data;
using bitirme_projesi.Models;
using Microsoft.EntityFrameworkCore;

namespace bitirme_projesi.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class FavoriteController : ControllerBase
    {
        private readonly AppDbContext _context;

        public FavoriteController(AppDbContext context)
        {
            _context = context;
        }

        private int RequireUserId() =>
            CurrentUser.GetUserId(User) ?? throw new InvalidOperationException("Kullanıcı kimliği yok.");

        [HttpGet("count")]
        public IActionResult Count()
        {
            var currentId = RequireUserId();
            return Ok(new { count = _context.Favorites.Count(f => f.UserId == currentId) });
        }

        [HttpGet("ids")]
        public IActionResult Ids()
        {
            var currentId = RequireUserId();
            var ids = _context.Favorites
                .Where(f => f.UserId == currentId)
                .Select(f => f.ProductId)
                .ToList();
            return Ok(ids);
        }

        [HttpPost]
        public IActionResult AddToFavorites([FromBody] Favorite dto)
        {
            var currentId = RequireUserId();
            var product = _context.Products.Find(dto.ProductId);

            if (product == null || !product.IsApproved)
                return BadRequest(new { message = "Ürün bulunamadı." });

            var alreadyFav = _context.Favorites
                .FirstOrDefault(f => f.UserId == currentId && f.ProductId == dto.ProductId);

            if (alreadyFav != null)
                return BadRequest(new { message = "Ürün zaten favorilerde ❤️" });

            _context.Favorites.Add(new Favorite
            {
                UserId = currentId,
                ProductId = dto.ProductId
            });
            _context.SaveChanges();

            return Ok(new { message = "Ürün favorilere eklendi ❤️" });
        }

        [HttpPost("toggle")]
        public IActionResult Toggle([FromBody] Favorite dto)
        {
            var currentId = RequireUserId();
            var product = _context.Products.Find(dto.ProductId);
            if (product == null || !product.IsApproved)
                return BadRequest(new { message = "Ürün bulunamadı." });

            var existing = _context.Favorites.FirstOrDefault(f => f.UserId == currentId && f.ProductId == dto.ProductId);
            if (existing != null)
            {
                _context.Favorites.Remove(existing);
                _context.SaveChanges();
                return Ok(new { favorited = false, message = "Favoriden kaldırıldı." });
            }

            _context.Favorites.Add(new Favorite { UserId = currentId, ProductId = dto.ProductId });
            _context.SaveChanges();
            return Ok(new { favorited = true, message = "Ürün favorilere eklendi ❤️" });
        }

        [HttpGet("get/{userId}")]
        public IActionResult GetFavorites(int userId)
        {
            var currentId = RequireUserId();
            if (currentId != userId)
                return StatusCode(403, new { message = "Sadece kendi favorilerinizi görebilirsiniz." });

            var favorites = _context.Favorites
                .Include(f => f.Product)
                .Where(f => f.UserId == currentId && f.Product != null && f.Product.IsApproved)
                .Select(f => new
                {
                    f.Id,
                    Product = new
                    {
                        f.Product.Id,
                        f.Product.Name,
                        f.Product.Description,
                        f.Product.Price,
                        f.Product.ImageUrl
                    }
                })
                .ToList();

            return Ok(favorites);
        }

        [HttpDelete("{id}")]
        public IActionResult RemoveFavorite(int id)
        {
            var currentId = RequireUserId();
            var fav = _context.Favorites.FirstOrDefault(f => f.Id == id && f.UserId == currentId);
            if (fav == null) return NotFound("Favori bulunamadı");

            _context.Favorites.Remove(fav);
            _context.SaveChanges();

            return Ok(new { message = "Favoriden kaldırıldı ❌" });
        }
    }
}
