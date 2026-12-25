using bitirme_projesi.Data;
using Microsoft.EntityFrameworkCore;

namespace bitirme_projesi.Services
{
    public static class ProductSizeRules
    {
        public static async Task<(bool required, HashSet<string> allowed)> GetAsync(AppDbContext db, int productId)
        {
            var bedenler = await db.urun_beden
                .Include(x => x.Beden)
                .Where(x => x.ProductId == productId)
                .Select(x => x.Beden.BedenAdi)
                .ToListAsync();

            var numaralar = await db.urun_numara
                .Include(x => x.Numara)
                .Where(x => x.ProductId == productId)
                .Select(x => x.Numara.NumaraDegeri.ToString())
                .ToListAsync();

            var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in bedenler)
                if (!string.IsNullOrWhiteSpace(item))
                    allowed.Add(item.Trim());
            foreach (var item in numaralar)
                if (!string.IsNullOrWhiteSpace(item))
                    allowed.Add(item.Trim());

            return (allowed.Count > 0, allowed);
        }

        public static string? Validate(string? selectedSize, bool required, HashSet<string> allowed)
        {
            if (!required)
                return null;

            if (string.IsNullOrWhiteSpace(selectedSize))
                return "Bu ürün için beden veya numara seçmelisiniz.";

            if (!allowed.Contains(selectedSize.Trim()))
                return "Seçilen beden veya numara bu ürüne ait değil.";

            return null;
        }
    }
}
