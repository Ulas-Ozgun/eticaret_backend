using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using bitirme_projesi.Auth;
using bitirme_projesi.Data;
using bitirme_projesi.Models;
using bitirme_projesi.Services;
using Microsoft.EntityFrameworkCore;
using System.Data;

namespace bitirme_projesi.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class CartController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly IConfiguration _config;
        private readonly EmailSender _email;

        public CartController(AppDbContext context, IConfiguration config, EmailSender email)
        {
            _context = context;
            _config = config;
            _email = email;
        }

        private int RequireUserId() =>
            CurrentUser.GetUserId(User) ?? throw new InvalidOperationException("Kullanıcı kimliği yok.");

        [HttpGet("count")]
        public IActionResult Count()
        {
            var currentId = RequireUserId();
            var count = _context.Carts.Where(c => c.UserId == currentId).Sum(c => (int?)c.Quantity) ?? 0;
            return Ok(new { count });
        }

        [HttpGet("get/{userId}")]
        public IActionResult GetCart(int userId)
        {
            var currentId = RequireUserId();
            if (currentId != userId)
                return StatusCode(403, new { message = "Sadece kendi sepetinizi görebilirsiniz." });

            var cartItems = _context.Carts
                .Include(c => c.Product)
                .Where(c => c.UserId == currentId)
                .Select(c => new
                {
                    c.Id,
                    c.Quantity,
                    c.Size,
                    Product = new
                    {
                        c.Product.Id,
                        c.Product.Name,
                        c.Product.Description,
                        c.Product.Price,
                        c.Product.ImageUrl,
                        c.Product.Stock,
                        c.Product.IsApproved
                    },
                    Total = c.Product.Price * c.Quantity
                })
                .ToList();

            var total = cartItems.Sum(c => c.Total);
            var shippingFee = ShippingRules.FeeFor(total, _config);
            return Ok(new
            {
                message = "Sepet başarıyla getirildi.",
                cartItems,
                totalCartAmount = total,
                shippingFee,
                grandTotal = total + shippingFee,
                freeShippingMinimum = _config.GetValue("Shop:FreeShippingMinimum", 750m)
            });
        }

        [HttpPost]
        public async Task<IActionResult> AddToCart([FromBody] AddCartItemDto dto)
        {
            var currentId = RequireUserId();
            if (dto.Quantity <= 0)
                return BadRequest(new { message = "Adet 1 veya daha büyük olmalıdır." });

            var product = await _context.Products.FirstOrDefaultAsync(p => p.Id == dto.ProductId);
            if (product == null)
                return BadRequest(new { message = "Ürün bulunamadı." });
            if (!product.IsApproved)
                return BadRequest(new { message = "Bu ürün satışta değil." });
            if (product.Stock <= 0)
                return BadRequest(new { message = "Ürün tükendi." });

            var (required, allowed) = await ProductSizeRules.GetAsync(_context, product.Id);
            var sizeError = ProductSizeRules.Validate(dto.SelectedSize, required, allowed);
            if (sizeError != null)
                return BadRequest(new { message = sizeError });

            var size = required ? dto.SelectedSize!.Trim() : (dto.SelectedSize ?? "");

            var existingItem = _context.Carts.FirstOrDefault(
                c => c.UserId == currentId &&
                     c.ProductId == dto.ProductId &&
                     c.Size == size
            );

            var nextQty = (existingItem?.Quantity ?? 0) + dto.Quantity;
            if (nextQty > product.Stock)
                return BadRequest(new { message = $"Stok yetersiz. En fazla {product.Stock} adet ekleyebilirsiniz." });

            if (existingItem != null)
            {
                existingItem.Quantity = nextQty;
            }
            else
            {
                _context.Carts.Add(new Cart
                {
                    UserId = currentId,
                    ProductId = dto.ProductId,
                    Quantity = dto.Quantity,
                    Size = size
                });
            }

            await _context.SaveChangesAsync();
            return Ok(new { message = "Ürün sepete eklendi." });
        }

        [HttpPost("purchase/{userId}")]
        public async Task<IActionResult> Purchase(int userId, [FromBody] CheckoutDto checkout)
        {
            var currentId = RequireUserId();
            if (currentId != userId)
                return StatusCode(403, new { message = "Sadece kendi sepetinizi satın alabilirsiniz." });

            var checkoutError = ValidateCheckout(checkout);
            if (checkoutError != null)
                return BadRequest(new { message = checkoutError });

            await using var tx = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);

            var cartItems = await _context.Carts
                .Where(c => c.UserId == currentId)
                .ToListAsync();

            if (!cartItems.Any())
            {
                await tx.RollbackAsync();
                return BadRequest(new { message = "Sepetiniz boş." });
            }

            var cartTotal = 0m;
            foreach (var preview in cartItems)
            {
                var previewProduct = await _context.Products.AsNoTracking().FirstOrDefaultAsync(p => p.Id == preview.ProductId);
                if (previewProduct != null)
                    cartTotal += previewProduct.Price * preview.Quantity;
            }
            var shippingFee = ShippingRules.FeeFor(cartTotal, _config);
            var shippingAssigned = false;
            var createdOrders = new List<Order>();

            foreach (var item in cartItems)
            {
                var product = await _context.Products.FirstOrDefaultAsync(p => p.Id == item.ProductId);
                if (product == null)
                {
                    await tx.RollbackAsync();
                    return BadRequest(new { message = "Sepetteki bir ürün artık yok." });
                }

                if (!product.IsApproved)
                {
                    await tx.RollbackAsync();
                    return BadRequest(new { message = $"{product.Name} artık satışta değil." });
                }

                if (item.Quantity <= 0)
                {
                    await tx.RollbackAsync();
                    return BadRequest(new { message = "Sepette geçersiz adet var." });
                }

                var (required, allowed) = await ProductSizeRules.GetAsync(_context, product.Id);
                var sizeError = ProductSizeRules.Validate(item.Size, required, allowed);
                if (sizeError != null)
                {
                    await tx.RollbackAsync();
                    return BadRequest(new { message = $"{product.Name}: {sizeError}" });
                }

                if (product.Stock < item.Quantity)
                {
                    await tx.RollbackAsync();
                    return BadRequest(new { message = $"{product.Name} ürünü için yeterli stok yok." });
                }

                var lineShipping = shippingAssigned ? 0 : shippingFee;
                shippingAssigned = true;

                var order = new Order
                {
                    UserId = currentId,
                    ProductId = product.Id,
                    Size = item.Size,
                    Quantity = item.Quantity,
                    UnitPrice = product.Price,
                    TotalPrice = product.Price * item.Quantity,
                    ProductName = product.Name,
                    ShippingName = checkout.FullName!.Trim(),
                    Phone = checkout.Phone!.Trim(),
                    Address = checkout.Address!.Trim(),
                    City = checkout.City!.Trim(),
                    PaymentMethod = checkout.PaymentMethod!.Trim(),
                    ShippingFee = lineShipping,
                    Status = OrderStatuses.Pending
                };
                _context.Orders.Add(order);
                createdOrders.Add(order);

                product.Stock -= item.Quantity;
                product.Status = product.Stock > 0 ? "Stokta var" : "Tükendi";
            }

            _context.Carts.RemoveRange(cartItems);
            await _context.SaveChangesAsync();
            await tx.CommitAsync();

            var buyer = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == currentId);
            if (!string.IsNullOrWhiteSpace(buyer?.Email))
            {
                var lines = string.Join(Environment.NewLine, createdOrders.Select(o => $"- {o.ProductName} x{o.Quantity}"));
                await _email.SendAsync(
                    buyer.Email,
                    "ÖZGÜN SHOP siparişiniz alındı",
                    $"Merhaba {buyer.Name},{Environment.NewLine}{Environment.NewLine}Siparişiniz alındı.{Environment.NewLine}{lines}{Environment.NewLine}Kargo: {shippingFee:0.00} TL{Environment.NewLine}Toplam: {(cartTotal + shippingFee):0.00} TL");
            }

            return Ok(new
            {
                message = "Satın alma işlemi başarılı! 🎉",
                shippingFee,
                grandTotal = cartTotal + shippingFee
            });
        }

        [HttpPut("{id}")]
        public async Task<IActionResult> UpdateCartItem(int id, [FromBody] AddCartItemDto dto)
        {
            var currentId = RequireUserId();
            if (dto.Quantity <= 0)
                return BadRequest(new { message = "Adet 1 veya daha büyük olmalıdır." });

            var cartItem = await _context.Carts
                .Include(c => c.Product)
                .FirstOrDefaultAsync(c => c.Id == id && c.UserId == currentId);

            if (cartItem == null)
                return NotFound(new { message = "Ürün sepetinizde bulunamadı." });

            if (!cartItem.Product.IsApproved)
                return BadRequest(new { message = "Bu ürün satışta değil." });

            if (dto.Quantity > cartItem.Product.Stock)
                return BadRequest(new { message = $"Stok yetersiz. En fazla {cartItem.Product.Stock} adet." });

            cartItem.Quantity = dto.Quantity;
            await _context.SaveChangesAsync();

            return Ok(new
            {
                message = "Sepet öğesi güncellendi.",
                updatedItem = new
                {
                    cartItem.Id,
                    cartItem.Quantity,
                    Product = new
                    {
                        cartItem.Product.Id,
                        cartItem.Product.Name,
                        cartItem.Product.Price
                    },
                    Total = cartItem.Product.Price * cartItem.Quantity
                }
            });
        }

        [HttpDelete("{id}")]
        public IActionResult RemoveItem(int id)
        {
            var currentId = RequireUserId();
            var cartItem = _context.Carts.FirstOrDefault(c => c.Id == id && c.UserId == currentId);
            if (cartItem == null)
                return NotFound("Ürün bulunamadı.");

            _context.Carts.Remove(cartItem);
            _context.SaveChanges();
            return Ok("Ürün sepetten silindi.");
        }

        [HttpDelete("clear/{userId}")]
        public IActionResult ClearCart(int userId)
        {
            var currentId = RequireUserId();
            if (currentId != userId)
                return StatusCode(403, new { message = "Sadece kendi sepetinizi temizleyebilirsiniz." });

            var userCartItems = _context.Carts.Where(c => c.UserId == currentId).ToList();
            if (!userCartItems.Any())
                return NotFound(new { message = "Sepet zaten boş." });

            _context.Carts.RemoveRange(userCartItems);
            _context.SaveChanges();
            return Ok(new { message = "Sepet başarıyla temizlendi." });
        }

        private static string? ValidateCheckout(CheckoutDto? checkout)
        {
            if (checkout == null)
                return "Teslimat bilgileri zorunludur.";
            if (string.IsNullOrWhiteSpace(checkout.FullName) || checkout.FullName.Trim().Length < 3)
                return "Ad soyad zorunludur.";
            if (string.IsNullOrWhiteSpace(checkout.Phone) || checkout.Phone.Trim().Length < 10)
                return "Geçerli bir telefon girin.";
            if (string.IsNullOrWhiteSpace(checkout.Address) || checkout.Address.Trim().Length < 8)
                return "Açık adres zorunludur.";
            if (string.IsNullOrWhiteSpace(checkout.City))
                return "Şehir zorunludur.";
            if (checkout.PaymentMethod is not ("KapidaOdeme" or "Kart"))
                return "Ödeme yöntemi Kapıda ödeme veya Kart olmalıdır.";
            return null;
        }
    }
}
