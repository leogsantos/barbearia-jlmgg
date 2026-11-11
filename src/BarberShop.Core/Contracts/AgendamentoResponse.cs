namespace BarberShop.Contracts;

/// <summary>
/// Representação de leitura da reserva, sem expor entidades de usuário ou credenciais.
/// Os identificadores permitem relacionar serviço e barbeiro aos respectivos catálogos;
/// os nomes facilitam a exibição sem uma consulta extra para cada item da agenda.
/// </summary>
public sealed class AgendamentoResponse
{
    public int AgendamentoId { get; init; }
    public int UsuarioId { get; init; }
    public int ServicoId { get; init; }
    public string Servico { get; init; } = string.Empty;
    public int BarbeiroId { get; init; }
    public string Barbeiro { get; init; } = string.Empty;
    // O consumidor recebe a hora local da barbearia, no mesmo contrato sem offset usado
    // na entrada. O status representa o estado salvo; não é uma opção de edição do cliente.
    public DateTime DataHora { get; init; }
    public string Status { get; init; } = string.Empty;
    // Nulo significa "a consultar"; substituir por zero apresentaria um serviço gratuito.
    public decimal? ValorTotal { get; init; }
    public string NomeCliente { get; init; } = string.Empty;
    public string TelefoneCliente { get; init; } = string.Empty;
    public string? Observacoes { get; init; }
}
