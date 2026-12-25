using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using bitirme_projesi.Auth;
using bitirme_projesi.Data;
using bitirme_projesi.Models;
using bitirme_projesi.Services;
using System.Data;

namespace bitirme_projesi.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class OrderController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly EmailSender _email;

        public OrderController(AppDbContext context, EmailSender email)
        {
            _context = context;
            _email = email;
        }

        private int RequireUserId() =>
            CurrentUser.GetUserId(User) ?? throw new InvalidOperationException("Kullanıcı kimliği yok.");

        [HttpGet("user/{userId}")]
        public IActionResult GetUserOrders(int userId)
        {
            var currentId = RequireUserId();
            if (currentId != userId && !CurrentUser.IsAdmin(User))
                return StatusCode(403, new { message = "Sadece kendi siparişlerinizi görebilirsiniz." });

            var orders = _context.Orders
                .Include(o => o.Product)
                .Where(o => o.UserId == userId)
                .OrderByDescending(o => o.OrderDate)
                .Select(o => new
                {
                    o.Id,
                    o.Size,
                    o.Quantity,
                    o.TotalPrice,
                    o.UnitPrice,
                    o.OrderDate,
                    o.Status,
                    o.ShippingName,
                    o.Phone,
                    o.Address,
                    o.City,
                    o.PaymentMethod,
                    o.ShippingFee,
                    o.Carrier,
                    o.TrackingNumber,
                    Product = new
                    {
                        Name = o.ProductName ?? (o.Product != null ? o.Product.Name : "Silinmiş Ürün"),
                        ImageUrl = o.Product != null ? o.Product.ImageUrl : null,
                        Price = o.UnitPrice > 0 ? o.UnitPrice : o.TotalPrice
                    }
                })
                .ToList();

            return Ok(orders);
        }

        [HttpGet("all")]
        public IActionResult GetAllOrders([FromQuery] int? sellerId = null)
        {
            var currentId = RequireUserId();
            var query = _context.Orders
                .Include(o => o.Product)
                    .ThenInclude(p => p.Seller)
                .Include(o => o.User)
                .AsQueryable();

            if (sellerId.HasValue)
            {
                if (!CurrentUser.IsSeller(User) || currentId != sellerId.Value)
                    return StatusCode(403, new { message = "Bu siparişlere erişim yetkiniz yok." });

                query = query.Where(o => o.Product != null && o.Product.SellerId == sellerId.Value);
            }
            else if (!CurrentUser.IsAdmin(User))
            {
                return StatusCode(403, new { message = "Bu siparişlere erişim yetkiniz yok." });
            }

            var orders = query
                .Select(o => new {
                    o.Id,
                    UserName = o.User != null ? o.User.Name : "Bilinmiyor",
                    UserEmail = o.User != null ? o.User.Email : "—",
                    ProductName = o.ProductName ?? (o.Product != null ? o.Product.Name : "Silinmiş Ürün"),
                    ProductPrice = o.UnitPrice > 0 ? o.UnitPrice : (o.Quantity > 0 ? o.TotalPrice / o.Quantity : o.TotalPrice),
                    ProductId = o.Product != null ? o.Product.Id : 0,
                    SellerId = o.Product != null && o.Product.Seller != null ? o.Product.Seller.Id : (int?)null,
                    o.Quantity,
                    o.TotalPrice,
                    o.Status,
                    o.OrderDate,
                    o.ShippingName,
                    o.Phone,
                    o.Address,
                    o.City,
                    o.PaymentMethod,
                    o.ShippingFee,
                    o.Carrier,
                    o.TrackingNumber
                })
                .OrderByDescending(o => o.OrderDate)
                .ToList();

            return Ok(orders);
        }

        [HttpPut("{id}")]
        public async Task<IActionResult> UpdateOrderStatus(int id, [FromBody] UpdateOrderStatusDto dto, [FromQuery] int? sellerId = null)
        {
            if (dto == null || !OrderStatuses.IsAllowed(dto.Status))
                return BadRequest(new { message = "Geçerli bir durum bilgisi gönderilmedi." });

            var currentId = RequireUserId();
            var order = await _context.Orders
                .Include(o => o.Product)
                .FirstOrDefaultAsync(o => o.Id == id);

            if (order == null)
                return NotFound(new { message = "Sipariş bulunamadı." });

            if (sellerId.HasValue)
            {
                if (!CurrentUser.IsSeller(User) || currentId != sellerId.Value)
                    return StatusCode(403, new { message = "Bu siparişi güncelleme yetkiniz yok." });

                if (order.Product == null || order.Product.SellerId != sellerId.Value)
                    return StatusCode(403, new { message = "Sadece kendi ürünlerinizin siparişlerini güncelleyebilirsiniz." });
            }
            else if (!CurrentUser.IsAdmin(User))
            {
                return StatusCode(403, new { message = "Bu siparişi güncelleme yetkiniz yok." });
            }

            if (!OrderStatuses.CanTransition(order.Status, dto.Status))
                return BadRequest(new { message = $"{order.Status} durumundan {dto.Status} durumuna geçilemez." });

            if (dto.Status == OrderStatuses.Shipped)
            {
                var carrier = string.IsNullOrWhiteSpace(dto.Carrier) ? order.Carrier : dto.Carrier.Trim();
                var tracking = string.IsNullOrWhiteSpace(dto.TrackingNumber) ? order.TrackingNumber : dto.TrackingNumber.Trim();
                if (string.IsNullOrWhiteSpace(carrier) || string.IsNullOrWhiteSpace(tracking) || tracking.Length < 6)
                    return BadRequest(new { message = "Kargoya vermek için kargo firması ve en az 6 karakterlik takip numarası gerekli." });

                order.Carrier = carrier;
                order.TrackingNumber = tracking;
            }

            if (dto.Status == OrderStatuses.Cancelled && order.Status != OrderStatuses.Cancelled)
                Restock(order);

            order.Status = dto.Status;
            await _context.SaveChangesAsync();

            var buyer = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == order.UserId);
            if (!string.IsNullOrWhiteSpace(buyer?.Email))
            {
                var trackingLine = string.IsNullOrWhiteSpace(order.TrackingNumber)
                    ? ""
                    : $"{Environment.NewLine}Kargo: {order.Carrier} / {order.TrackingNumber}";
                await _email.SendAsync(
                    buyer.Email,
                    $"ÖZGÜN SHOP sipariş durumu: {order.Status}",
                    $"Sipariş #{order.Id} durumu {order.Status} oldu.{trackingLine}");
            }

            return Ok(new { message = "Sipariş durumu güncellendi." });
        }

        [HttpPost("{id}/cancel")]
        public async Task<IActionResult> CancelOrder(int id)
        {
            var currentId = RequireUserId();
            var order = await _context.Orders.Include(o => o.Product).FirstOrDefaultAsync(o => o.Id == id);
            if (order == null)
                return NotFound(new { message = "Sipariş bulunamadı." });

            if (order.UserId != currentId && !CurrentUser.IsAdmin(User))
                return StatusCode(403, new { message = "Bu siparişi iptal etme yetkiniz yok." });

            if (order.Status != OrderStatuses.Pending)
                return BadRequest(new { message = "Yalnızca beklemedeki sipariş iptal edilebilir." });

            Restock(order);
            order.Status = OrderStatuses.Cancelled;
            await _context.SaveChangesAsync();

            var buyer = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == order.UserId);
            if (!string.IsNullOrWhiteSpace(buyer?.Email))
            {
                await _email.SendAsync(
                    buyer.Email,
                    "ÖZGÜN SHOP sipariş iptali",
                    $"Sipariş #{order.Id} iptal edildi.");
            }

            return Ok(new { message = "Sipariş iptal edildi ve stok iade edildi." });
        }

        [HttpDelete("{id}")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> DeleteOrder(int id)
        {
            await using var tx = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            var order = await _context.Orders.Include(o => o.Product).FirstOrDefaultAsync(o => o.Id == id);

            if (order == null)
            {
                await tx.RollbackAsync();
                return NotFound(new { message = "Silinecek sipariş bulunamadı." });
            }

            if (order.Status != OrderStatuses.Cancelled)
                Restock(order);

            _context.Orders.Remove(order);
            await _context.SaveChangesAsync();
            await tx.CommitAsync();

            return Ok(new { message = "Sipariş silindi ve stok iade edildi." });
        }

        private void Restock(Order order)
        {
            if (order.Product == null)
                return;

            order.Product.Stock += order.Quantity;
            order.Product.Status = order.Product.Stock > 0 ? "Stokta var" : "Tükendi";
        }
    }
}
