using BarberShop.Contracts;

namespace BarberShop.Services;

/// <summary>
/// Contrato compartilhado pelos adaptadores Web e API. As implementações validam
/// a identidade ativa, o acesso ao registro e as regras de agenda antes de persistir.
/// O parâmetro usuarioId é obtido da sessão autenticada; na criação administrativa,
/// pode identificar o cliente escolhido por um administrador já autorizado.
/// </summary>
public interface IAgendamentoService
{
    /// <summary>Consulta o histórico completo do usuário, incluindo reservas canceladas.</summary>
    Task<IReadOnlyList<AgendamentoResponse>> ListarMeusAsync(int usuarioId, CancellationToken ct = default);

    /// <summary>
    /// Consulta um registro do proprietário. O acesso administrativo é uma decisão do
    /// adaptador autenticado, nunca um campo livre recebido no corpo da requisição.
    /// </summary>
    Task<AgendamentoResponse> ObterAsync(int id, int usuarioId, bool administrador = false, CancellationToken ct = default);

    /// <summary>Cria uma reserva com preço e status definidos exclusivamente pelo servidor.</summary>
    Task<AgendamentoResponse> CriarAsync(int usuarioId, AgendamentoRequest request, CancellationToken ct = default);

    /// <summary>Remarca uma reserva confirmada sem transferir seu proprietário ou recriar seu cadastro.</summary>
    Task<AgendamentoResponse> AtualizarAsync(int id, int usuarioId, AgendamentoRequest request, bool administrador = false, CancellationToken ct = default);

    /// <summary>Cancela sem excluir o histórico; repetir o mesmo cancelamento é permitido.</summary>
    Task CancelarAsync(int id, int usuarioId, bool administrador = false, CancellationToken ct = default);
}
