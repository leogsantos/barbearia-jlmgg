namespace BarberShop.Services;

// The transport maps this expected domain failure to an HTTP response.
public sealed class RegraNegocioException(int statusCode, string mensagem) : Exception(mensagem)
{
    public int StatusCode { get; } = statusCode;
}
