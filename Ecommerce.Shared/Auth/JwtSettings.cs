namespace Ecommerce.Shared.Auth;

public sealed class JwtSettings
{
    public const string SectionName = "Jwt";

    public string Key { get; set; } = "EcommerceSecretKey_SuperSecure_256bit!!";
    public string Issuer { get; set; } = "Ecommerce.Microservices";
    public string Audience { get; set; } = "Ecommerce.Clients";
    public int ExpiryMinutes { get; set; } = 60;
}
