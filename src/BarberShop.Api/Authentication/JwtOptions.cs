namespace BarberShop.Api.Authentication;

public sealed class JwtOptions
{
    public string Key { get; set; } = "";
    public string Issuer { get; set; } = "BarberShop.Api";
    public string Audience { get; set; } = "BarberShop.Mobile";
    public int ExpirationMinutes { get; set; } = 60;
}
