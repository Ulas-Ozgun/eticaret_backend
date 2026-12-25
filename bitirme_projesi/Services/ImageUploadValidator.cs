namespace bitirme_projesi.Services
{
    public static class ImageUploadValidator
    {
        public const long MaxBytes = 5 * 1024 * 1024;

        private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".jpg", ".jpeg", ".png", ".webp", ".gif"
        };

        private static readonly HashSet<string> AllowedContentTypes = new(StringComparer.OrdinalIgnoreCase)
        {
            "image/jpeg", "image/png", "image/webp", "image/gif"
        };

        public static string? Validate(IFormFile? file, bool required = false)
        {
            if (file == null || file.Length == 0)
                return required ? "Görsel zorunludur." : null;

            if (file.Length > MaxBytes)
                return "Görsel en fazla 5 MB olabilir.";

            var ext = Path.GetExtension(file.FileName);
            if (string.IsNullOrWhiteSpace(ext) || !AllowedExtensions.Contains(ext))
                return "Yalnızca jpg, png, webp veya gif yüklenebilir.";

            if (!string.IsNullOrWhiteSpace(file.ContentType) &&
                !AllowedContentTypes.Contains(file.ContentType) &&
                file.ContentType != "application/octet-stream")
                return "Geçersiz görsel türü.";

            return null;
        }

        public static async Task<string> SaveAsync(IFormFile file, string webRoot)
        {
            var uploadsFolder = Path.Combine(webRoot, "images");
            Directory.CreateDirectory(uploadsFolder);

            var uniqueFileName = Guid.NewGuid() + Path.GetExtension(file.FileName).ToLowerInvariant();
            var filePath = Path.Combine(uploadsFolder, uniqueFileName);

            await using var stream = new FileStream(filePath, FileMode.Create);
            await file.CopyToAsync(stream);

            return $"images/{uniqueFileName}";
        }
    }
}
