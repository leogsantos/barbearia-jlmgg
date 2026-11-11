using System.ComponentModel.DataAnnotations;

namespace BarberShop.Contracts;

/// <summary>
/// Dados que o cliente pode escolher ao reservar ou remarcar. A ausência de usuário,
/// preço e status é intencional: a sessão identifica o proprietário e o serviço de
/// negócio define os demais valores. O DTO mantém esse contrato separado da entidade
/// persistida, que possui campos administrativos e relacionamentos do banco.
/// </summary>
public sealed class AgendamentoRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "Selecione um serviço válido.")]
    public int ServicoId { get; init; }

    [Range(1, int.MaxValue, ErrorMessage = "Selecione um barbeiro válido.")]
    public int BarbeiroId { get; init; }

    /// <summary>
    /// Horário local de São Paulo, sem sufixo Z ou deslocamento UTC.
    /// Exemplo JSON: "2026-10-23T14:30:00".
    /// </summary>
    [Required]
    public DateTime DataHora { get; init; }

    // Na criação, o contato omitido vem do perfil; na edição, fica o da reserva.
    [MaxLength(100)]
    public string? NomeCliente { get; init; }

    [MaxLength(20)]
    public string? TelefoneCliente { get; init; }

    // Observações são opcionais. Os limites correspondem ao modelo persistido para
    // devolver um erro de validação compreensível antes de uma falha de gravação.
    [MaxLength(500)]
    public string? Observacoes { get; init; }
}
