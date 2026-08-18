namespace StockFlow.Api.Auth;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Secret { get; set; } = string.Empty;
    public string Issuer { get; set; } = "StockFlow";
    public string Audience { get; set; } = "StockFlow.Client";
    public int ExpiryMinutes { get; set; } = 120;
}
