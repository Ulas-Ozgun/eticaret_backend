namespace bitirme_projesi.Services
{
    public static class ProductionGuard
    {
        public static void Validate(IConfiguration config, IHostEnvironment env)
        {
            if (env.IsDevelopment())
                return;

            RequireSecret(config["Jwt:Key"], "Jwt:Key", 32, "ChangeMe", "YOUR_");
            RequireSecret(config["Jwt:AdminSetupKey"], "Jwt:AdminSetupKey", 16, "local-admin-setup", "YOUR_");

            var embedEnabled = !string.Equals(config["Embed:Enabled"], "false", StringComparison.OrdinalIgnoreCase);
            if (embedEnabled)
                RequireSecret(config["Embed:Key"], "Embed:Key", 16, "ozgun-local-embed-key", "YOUR_");

            var connection = config.GetConnectionString("DefaultConnection") ?? "";
            if (string.IsNullOrWhiteSpace(connection) ||
                connection.Contains("YOUR_DB_PASSWORD", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("Production bağlantı dizesi ortam değişkeninden gelmeli.");
            }

            if (ReadOrigins(config, env).Length == 0)
                throw new InvalidOperationException("Production için Cors:Origins gerekli.");

            RequirePresent(config["Smtp:Host"], "Smtp:Host");
            RequirePresent(config["Smtp:From"], "Smtp:From");
            RequirePresent(config["Shop:PublicUrl"], "Shop:PublicUrl");
            RequirePresent(config["Shop:ContactEmail"], "Shop:ContactEmail");

            var publicUrl = config["Shop:PublicUrl"] ?? "";
            if (!publicUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                !publicUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("Shop:PublicUrl http veya https ile başlamalı.");
            }
        }

        public static string[] ReadOrigins(IConfiguration config, IHostEnvironment env)
        {
            var raw = config["Cors:Origins"];
            if (!string.IsNullOrWhiteSpace(raw))
            {
                return raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            }

            if (env.IsDevelopment())
                return ["http://localhost:5173", "http://127.0.0.1:5173"];

            return [];
        }

        private static void RequirePresent(string? value, string name)
        {
            if (string.IsNullOrWhiteSpace(value))
                throw new InvalidOperationException($"{name} Production ortamında gerekli.");
        }

        private static void RequireSecret(string? value, string name, int minLength, params string[] banned)
        {
            if (string.IsNullOrWhiteSpace(value) || value.Length < minLength)
                throw new InvalidOperationException($"{name} Production ortamında en az {minLength} karakter olmalı.");

            foreach (var item in banned)
            {
                if (value.Contains(item, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException($"{name} Production ortamında yerel yer tutucu olamaz.");
            }
        }
    }
}
