using System.Security.Claims;

namespace bitirme_projesi.Auth
{
    public static class CurrentUser
    {
        public static int? GetUserId(ClaimsPrincipal user)
        {
            var raw = user.FindFirstValue(ClaimTypes.NameIdentifier);
            return int.TryParse(raw, out var id) ? id : null;
        }

        public static string? GetRole(ClaimsPrincipal user) =>
            user.FindFirstValue(ClaimTypes.Role);

        public static bool IsAdmin(ClaimsPrincipal user) =>
            string.Equals(GetRole(user), "Admin", StringComparison.Ordinal);

        public static bool IsSeller(ClaimsPrincipal user) =>
            string.Equals(GetRole(user), "Satıcı", StringComparison.Ordinal);
    }
}
