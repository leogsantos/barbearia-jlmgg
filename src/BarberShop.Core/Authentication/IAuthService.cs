using BarberShop.Models;

namespace BarberShop.Authentication;

// O retorno de cadastro/login é uma entidade interna: controllers devem projetar
// somente os dados públicos, sem serializar Usuario.Senha para o cliente.
public interface IAuthService
{
    Task<Usuario> RegistrarAsync(string nome, string email, string telefone, string senha, CancellationToken ct = default);
    Task<Usuario?> AutenticarAsync(string email, string senha, CancellationToken ct = default);
    // A solicitação não retorna código nem confirma que o e-mail está cadastrado.
    Task SolicitarRedefinicaoAsync(string email, CancellationToken ct = default);
    Task RedefinirSenhaAsync(string email, string codigo, string novaSenha, CancellationToken ct = default);
}
