using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BarberShop.Migrations
{
    /// <inheritdoc />
    public partial class trg_AlinharStatusConfirmadoSpCriarAgendamento : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
migrationBuilder.Sql(@"
CREATE OR ALTER PROCEDURE sp_CriarAgendamento
    @UsuarioId INT,
    @BarbeiroId INT,
    @ServicoId INT,
    @DataHora DATETIME2,
    @ValorTotal DECIMAL(18,2),
    @NomeCliente VARCHAR(150),
    @TelefoneCliente VARCHAR(20),
    @Observacoes VARCHAR(MAX) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    IF EXISTS (
        SELECT 1
        FROM Agendamento
        WHERE BarbeiroId = @BarbeiroId
          AND CAST(DataHora AS DATE) = CAST(@DataHora AS DATE)
          AND DATEPART(HOUR, DataHora) = DATEPART(HOUR, @DataHora)
          AND DATEPART(MINUTE, DataHora) = DATEPART(MINUTE, @DataHora)
          AND Status <> 'Cancelado'
    )
    BEGIN
        RAISERROR('O barbeiro já possui um agendamento neste horário.', 16, 1);
        RETURN;
    END

    INSERT INTO Agendamento (
        UsuarioId,
        BarbeiroId,
        ServicoId,
        DataHora,
        Status,
        ValorTotal,
        NomeCliente,
        TelefoneCliente,
        Observacoes,
        DataCriacao
    )
    VALUES (
        @UsuarioId,
        @BarbeiroId,
        @ServicoId,
        @DataHora,
        'Confirmado',
        @ValorTotal,
        @NomeCliente,
        @TelefoneCliente,
        @Observacoes,
        GETDATE()
    );

    SELECT CAST(SCOPE_IDENTITY() AS INT) AS Id;
END;
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
migrationBuilder.Sql(@"
CREATE OR ALTER PROCEDURE sp_CriarAgendamento
    @UsuarioId INT,
    @BarbeiroId INT,
    @ServicoId INT,
    @DataHora DATETIME2,
    @ValorTotal DECIMAL(18,2),
    @NomeCliente VARCHAR(150),
    @TelefoneCliente VARCHAR(20),
    @Observacoes VARCHAR(MAX) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    IF EXISTS (
        SELECT 1
        FROM Agendamento
        WHERE BarbeiroId = @BarbeiroId
          AND CAST(DataHora AS DATE) = CAST(@DataHora AS DATE)
          AND DATEPART(HOUR, DataHora) = DATEPART(HOUR, @DataHora)
          AND DATEPART(MINUTE, DataHora) = DATEPART(MINUTE, @DataHora)
          AND Status <> 'Cancelado'
    )
    BEGIN
        RAISERROR('O barbeiro já possui um agendamento neste horário.', 16, 1);
        RETURN;
    END

    INSERT INTO Agendamento (
        UsuarioId,
        BarbeiroId,
        ServicoId,
        DataHora,
        Status,
        ValorTotal,
        NomeCliente,
        TelefoneCliente,
        Observacoes,
        DataCriacao
    )
    VALUES (
        @UsuarioId,
        @BarbeiroId,
        @ServicoId,
        @DataHora,
        'Pendente',
        @ValorTotal,
        @NomeCliente,
        @TelefoneCliente,
        @Observacoes,
        GETDATE()
    );
END;
");
        }
    }
}
