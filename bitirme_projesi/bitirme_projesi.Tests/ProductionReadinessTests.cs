using bitirme_projesi.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace bitirme_projesi.Tests;

public class ProductionReadinessTests
{
    [Fact]
    public void Development_AllowsLocalPlaceholders()
    {
        var config = Config(new Dictionary<string, string?>
        {
            ["Jwt:Key"] = "OzgunShopLocalDevJwtKey_ChangeMe_32chars!",
            ["ConnectionStrings:DefaultConnection"] = "Host=localhost;Password=YOUR_DB_PASSWORD"
        });

        ProductionGuard.Validate(config, new FakeEnv(Environments.Development));
    }

    [Fact]
    public void Production_RejectsPlaceholderJwt()
    {
        var config = Config(ValidProduction());
        config["Jwt:Key"] = "OzgunShopLocalDevJwtKey_ChangeMe_32chars!";

        var error = Assert.Throws<InvalidOperationException>(
            () => ProductionGuard.Validate(config, new FakeEnv(Environments.Production)));

        Assert.Contains("Jwt:Key", error.Message);
    }

    [Fact]
    public void Production_AcceptsStrongSettings()
    {
        ProductionGuard.Validate(Config(ValidProduction()), new FakeEnv(Environments.Production));
    }

    [Fact]
    public void Shipping_IsFreeAtMinimum()
    {
        var config = Config(new Dictionary<string, string?>
        {
            ["Shop:ShippingFee"] = "49.90",
            ["Shop:FreeShippingMinimum"] = "750"
        });

        Assert.Equal(49.90m, ShippingRules.FeeFor(200m, config));
        Assert.Equal(0m, ShippingRules.FeeFor(750m, config));
    }

    [Fact]
    public void CookieSameSite_DefaultsToLax()
    {
        Assert.Equal(SameSiteMode.Lax, AuthCookie.ParseSameSite(null));
        Assert.Equal(SameSiteMode.None, AuthCookie.ParseSameSite("None"));
    }

    private static Dictionary<string, string?> ValidProduction() => new()
    {
        ["Jwt:Key"] = "ProdJwtKey_MustBeAtLeast32Chars!!",
        ["Jwt:AdminSetupKey"] = "prod-admin-setup-key",
        ["Embed:Key"] = "prod-embed-key-16",
        ["Embed:Enabled"] = "true",
        ["Cors:Origins"] = "https://shop.example",
        ["ConnectionStrings:DefaultConnection"] = "Host=db;Password=strong-db-password",
        ["Smtp:Host"] = "smtp.example",
        ["Smtp:From"] = "noreply@shop.example",
        ["Shop:PublicUrl"] = "https://shop.example",
        ["Shop:ContactEmail"] = "iletisim@shop.example"
    };

    [Fact]
    public void Production_RejectsMissingSmtp()
    {
        var config = Config(ValidProduction());
        config["Smtp:Host"] = "";

        var error = Assert.Throws<InvalidOperationException>(
            () => ProductionGuard.Validate(config, new FakeEnv(Environments.Production)));

        Assert.Contains("Smtp:Host", error.Message);
    }

    [Fact]
    public async Task Gemini_AllowsMissingKey()
    {
        var gemini = new GeminiService(Config(new Dictionary<string, string?>()));
        Assert.False(gemini.IsConfigured);
        Assert.Equal(string.Empty, await gemini.SummarizeReviews(["iyi ürün"]));
    }

    private static IConfiguration Config(Dictionary<string, string?> values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values).Build();

    private sealed class FakeEnv : IHostEnvironment
    {
        public FakeEnv(string environmentName) => EnvironmentName = environmentName;

        public string EnvironmentName { get; set; }
        public string ApplicationName { get; set; } = "tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
