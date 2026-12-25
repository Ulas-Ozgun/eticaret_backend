namespace bitirme_projesi.Services
{
    public static class ShippingRules
    {
        public static decimal FeeFor(decimal cartTotal, IConfiguration config)
        {
            var fee = config.GetValue("Shop:ShippingFee", 49.90m);
            var freeMinimum = config.GetValue("Shop:FreeShippingMinimum", 750m);
            if (cartTotal <= 0 || cartTotal >= freeMinimum)
                return 0;
            return fee;
        }
    }
}
