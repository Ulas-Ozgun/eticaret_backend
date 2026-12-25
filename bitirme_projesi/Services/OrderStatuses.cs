namespace bitirme_projesi.Services
{
    public static class OrderStatuses
    {
        public const string Pending = "Beklemede";
        public const string Preparing = "Hazırlanıyor";
        public const string Shipped = "Kargoda";
        public const string Delivered = "Teslim Edildi";
        public const string Cancelled = "İptal";

        public static readonly string[] All =
        {
            Pending, Preparing, Shipped, Delivered, Cancelled
        };

        public static bool IsAllowed(string? status) =>
            !string.IsNullOrWhiteSpace(status) && All.Contains(status);

        public static bool CanTransition(string? current, string next)
        {
            if (!IsAllowed(next))
                return false;

            current ??= Pending;
            if (current == next)
                return true;

            return current switch
            {
                Pending => next is Preparing or Cancelled,
                Preparing => next is Shipped or Cancelled,
                Shipped => next is Delivered,
                Delivered => false,
                Cancelled => false,
                _ => false
            };
        }

        public static bool RestocksOnCancel(string? status) =>
            status is not Cancelled;
    }
}
