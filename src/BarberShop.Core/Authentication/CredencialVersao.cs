using System.Security.Cryptography;
using System.Text;
using BarberShop.Models;

namespace BarberShop.Authentication;

public static class CredencialVersao
{
    public const string ClaimType = "CredencialVersao";

    public static string Gerar(Usuario usuario) => Gerar(usuario.Senha);

    // Cookies e JWT levam apenas esta impressão, nunca o hash usado para verificar
    // senhas. Ao trocar a senha, o hash com salt também muda; comparar a impressão
    // com a conta atual permite rejeitar sessões emitidas antes dessa alteração.
    // Isto não substitui a assinatura do token nem a validação de usuário ativo/papel.
    public static string Gerar(string senhaHash) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(senhaHash)));
}
