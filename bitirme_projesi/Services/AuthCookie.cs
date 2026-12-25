namespace bitirme_projesi.Services
{
    public static class AuthCookie
    {
        public const string Name = "ozgun_token";

        public static CookieOptions Create(HttpRequest request, IConfiguration config, DateTimeOffset? expires)
        {
            var sameSite = ParseSameSite(config["Auth:CookieSameSite"]);
            var forceSecure = string.Equals(config["Auth:CookieSecure"], "true", StringComparison.OrdinalIgnoreCase);

            return new CookieOptions
            {
                HttpOnly = true,
                Secure = request.IsHttps || forceSecure || sameSite == SameSiteMode.None,
                SameSite = sameSite,
                Expires = expires,
                Path = "/"
            };
        }

        public static SameSiteMode ParseSameSite(string? value)
        {
            if (string.Equals(value, "None", StringComparison.OrdinalIgnoreCase))
                return SameSiteMode.None;
            if (string.Equals(value, "Strict", StringComparison.OrdinalIgnoreCase))
                return SameSiteMode.Strict;
            return SameSiteMode.Lax;
        }
    }
}
