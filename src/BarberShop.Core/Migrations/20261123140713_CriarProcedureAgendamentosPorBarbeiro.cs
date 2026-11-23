using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BarberShop.Migrations
{
    /// <inheritdoc />
    public partial class CriarProcedureAgendamentosPorBarbeiro : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE OR ALTER PROCEDURE dbo.sp_AgendamentosPorBarbeiro
                    @BarbeiroId INT,
                    @Data DATE
                AS
                BEGIN
                    SET NOCOUNT ON;

                    SELECT AgendamentoId, UsuarioId, BarbeiroId, ServicoId, DataHora, Status,
                           ValorTotal, NomeCliente, TelefoneCliente, Observacoes, DataCriacao
                    FROM dbo.Agendamento
                    WHERE BarbeiroId = @BarbeiroId
                      AND CAST(DataHora AS DATE) = @Data;
                END;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP PROCEDURE IF EXISTS dbo.sp_AgendamentosPorBarbeiro;");
        }
    }
}
