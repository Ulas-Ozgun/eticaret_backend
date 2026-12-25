namespace bitirme_projesi.Models
{
    public class UpdateOrderStatusDto
    {
        public string Status { get; set; }
        public string? Carrier { get; set; }
        public string? TrackingNumber { get; set; }
    }
}
