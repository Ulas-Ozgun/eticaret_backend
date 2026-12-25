namespace bitirme_projesi.Services
{
    public class PasswordService
    {
        public string Hash(string password) => BCrypt.Net.BCrypt.HashPassword(password);

        public bool Verify(string password, string stored)
        {
            if (string.IsNullOrEmpty(stored))
                return false;

            if (IsHashed(stored))
                return BCrypt.Net.BCrypt.Verify(password, stored);

            return stored == password;
        }

        public bool IsHashed(string stored) =>
            stored.StartsWith("$2a$") || stored.StartsWith("$2b$") || stored.StartsWith("$2y$");
    }
}
