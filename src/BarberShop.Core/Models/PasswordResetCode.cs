using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BarberShop.Models;

[Table("PasswordResetCode")]
public sealed class PasswordResetCode
{
    public int Id { get; set; }
    public int UsuarioId { get; set; }

    // Não existe uma coluna com o código legível. O serviço usa o mesmo mecanismo
    // de hash com salt das senhas, evitando uma tabela de códigos pronta para consulta.
    [Required, MaxLength(255)]
    public string CodigoHash { get; set; } = string.Empty;

    // UTC torna o prazo independente do fuso da máquina. UtilizadoEmUtc também é
    // preenchido ao bloquear por tentativas ou ao substituir o código por outro novo.
    public DateTimeOffset CriadoEmUtc { get; set; }
    public DateTimeOffset ExpiraEmUtc { get; set; }
    public DateTimeOffset? UtilizadoEmUtc { get; set; }
    public int Tentativas { get; set; }

    // A versão muda em cada tentativa/consumo. O EF exige a versão lida no UPDATE;
    // se outra requisição já gravou, há conflito e o consumo não é repetido. O Guid
    // funciona tanto no SQL Server quanto no SQLite, sem depender de rowversion.
    [ConcurrencyCheck]
    public Guid Versao { get; set; } = Guid.NewGuid();

    public Usuario? Usuario { get; set; }
}
