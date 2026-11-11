using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using BarberShop.Authentication;
using BarberShop.Models;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace BarberShop.Api.Authentication;

public sealed class JwtTokenService(IOptions<JwtOptions> options, TimeProvider timeProvider)
{
    /// <summary>
    /// Emite o comprovante de login usado pelo app nas chamadas seguintes.
    /// A verificação da senha já ocorreu no AuthService antes de chegar aqui.
    /// </summary>
    public (string Token, DateTimeOffset ExpiraEm) Criar(Usuario usuario)
    {
        var config = options.Value;
        var agora = timeProvider.GetUtcNow();
        var expiraEm = agora.AddMinutes(config.ExpirationMinutes);
        // Claims são os dados transportados pelo token. O JWT é assinado, não
        // criptografado: seu conteúdo pode ser lido pelo cliente. Por isso não há
        // senha, hash de senha ou dados de recuperação neste conjunto.
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, usuario.UsuarioId.ToString()),
            new Claim("UsuarioId", usuario.UsuarioId.ToString()),
            new Claim(ClaimTypes.Name, usuario.Nome),
            new Claim(ClaimTypes.Role, usuario.TipoUsuario),
            // Este marcador deriva da credencial e muda quando a senha muda.
            // A validação da API compara o marcador, sem devolver o hash original.
            new Claim(CredencialVersao.ClaimType, CredencialVersao.Gerar(usuario.Senha)),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };
        // Emissor e público limitam onde o token deve ser aceito. A assinatura
        // permite detectar alterações no conteúdo; expiração limita seu tempo de uso.
        var token = new JwtSecurityToken(config.Issuer, config.Audience, claims,
            notBefore: agora.UtcDateTime, expires: expiraEm.UtcDateTime,
            signingCredentials: new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(config.Key)), SecurityAlgorithms.HmacSha256));

        return (new JwtSecurityTokenHandler().WriteToken(token), expiraEm);
    }
}
