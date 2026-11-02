using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BarberShop.Migrations
{
    /// <inheritdoc />
    public partial class AdicionaTriggerValidaAgendamento : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
{
    migrationBuilder.Sql(@"
        CREATE OR ALTER TRIGGER trg_ValidaAgendamento
        ON Agendamento
        AFTER INSERT
        AS
        BEGIN
            SET NOCOUNT ON;

            IF EXISTS (SELECT 1 FROM inserted WHERE DataHora < GETDATE())
            BEGIN
                RAISERROR('Erro no Trigger: Não é permitido realizar agendamentos para datas ou horários no passado.', 16, 1);
                ROLLBACK TRANSACTION;
                RETURN;
            END

            IF EXISTS (
                SELECT 1 
                FROM Agendamento a
                INNER JOIN inserted i ON a.BarbeiroId = i.BarbeiroId AND a.DataHora = i.DataHora
                WHERE a.AgendamentoId <> i.AgendamentoId
            )
            BEGIN
                RAISERROR('Erro no Trigger: O barbeiro já possui um agendamento confirmado neste horário exato.', 16, 1);
                ROLLBACK TRANSACTION;
                RETURN;
            END
        END
    ");
}

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
{
    migrationBuilder.Sql("DROP TRIGGER IF EXISTS trg_ValidaAgendamento;");
}
    }
}
