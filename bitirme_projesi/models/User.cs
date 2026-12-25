using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace bitirme_projesi.Models
{
    public class User
    {
        public int Id { get; set; }

        [Required]
        public string? Name { get; set; }

        [Required, EmailAddress]
        public string? Email { get; set; }

        [Required]
        [JsonIgnore]
        public string? Password { get; set; }

        public string Role { get; set; } = "User";

        public bool SellerRequested { get; set; }

        [JsonIgnore]
        public string? PasswordResetToken { get; set; }

        [JsonIgnore]
        public DateTime? PasswordResetExpires { get; set; }
    }
}
