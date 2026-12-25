using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace bitirme_projesi.Models
{
    public class Order
    {
        [Key]
        public int Id { get; set; }

        [ForeignKey("User")]
        public int UserId { get; set; }
        public User User { get; set; }

        [ForeignKey("Product")]
        public int ProductId { get; set; }
        public Product Product { get; set; }

        public string? Size { get; set; }

        public int Quantity { get; set; }

        public decimal TotalPrice { get; set; }

        public decimal UnitPrice { get; set; }

        public string? ProductName { get; set; }

        public string? ShippingName { get; set; }

        public string? Phone { get; set; }

        public string? Address { get; set; }

        public string? City { get; set; }

        public string? PaymentMethod { get; set; }

        public decimal ShippingFee { get; set; }

        public string? Carrier { get; set; }

        public string? TrackingNumber { get; set; }

        public DateTime OrderDate { get; set; } = DateTime.UtcNow;
        public string Status { get; set; } = "Beklemede";
    }
}
