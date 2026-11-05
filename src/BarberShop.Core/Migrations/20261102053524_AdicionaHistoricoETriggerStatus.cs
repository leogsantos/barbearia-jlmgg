using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BarberShop.Migrations
{
    /// <inheritdoc />
    public partial class AdicionaHistoricoETriggerStatus : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
{
    // 1. Garante a criação da tabela de histórico caso não venha mapeada diretamente pelo EF Core
    migrationBuilder.CreateTable(
        name: "AgendamentoHistorico",
        columns: table => new
        {
            Id = table.Column<int>(type: "int", nullable: false)
                .Annotation("SqlServer:Identity", "1, 1"),
            AgendamentoId = table.Column<int>(type: "int", nullable: false),
            StatusAntigo = table.Column<string>(type: "nvarchar(max)", nullable: true),
            StatusNovo = table.Column<string>(type: "nvarchar(max)", nullable: true),
            DataAlteracao = table.Column<DateTime>(type: "datetime2", nullable: false)
        },
        constraints: table =>
        {
            table.PrimaryKey("PK_AgendamentoHistorico", x => x.Id);
            table.ForeignKey(
                name: "FK_AgendamentoHistorico_Agendamento_AgendamentoId",
                column: x => x.AgendamentoId,
                principalTable: "Agendamento",
                principalColumn: "AgendamentoId",
                onDelete: ReferentialAction.Cascade);
        });

    // 2. Cria o Trigger que monitora a alteração de status na tabela Agendamento
    migrationBuilder.Sql(@"
        CREATE OR ALTER TRIGGER trg_HistoricoStatusAgendamento
        ON Agendamento
        AFTER UPDATE
        AS
        BEGIN
            SET NOCOUNT ON;

            -- Se a coluna Status foi alterada
            IF UPDATE(Status)
            BEGIN
                INSERT INTO AgendamentoHistorico (AgendamentoId, StatusAntigo, StatusNovo, DataAlteracao)
                SELECT 
                    i.AgendamentoId,
                    d.Status AS StatusAntigo,
                    i.Status AS StatusNovo,
                    GETDATE()
                FROM inserted i
                INNER JOIN deleted d ON i.AgendamentoId = d.AgendamentoId
                WHERE ISNULL(d.Status, '') <> ISNULL(i.Status, '');
            END
        END
    ");
}

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
{
    migrationBuilder.Sql("DROP TRIGGER IF EXISTS trg_HistoricoStatusAgendamento;");
    migrationBuilder.DropTable(name: "AgendamentoHistorico");
}
    }
}
