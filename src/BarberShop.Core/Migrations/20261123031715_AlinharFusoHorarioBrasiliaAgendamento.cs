using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BarberShop.Migrations
{
    /// <inheritdoc />
    public partial class AlinharFusoHorarioBrasiliaAgendamento : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
CREATE OR ALTER TRIGGER dbo.trg_ValidaAgendamento
ON dbo.Agendamento
AFTER INSERT, UPDATE
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @AgoraBrt DATETIME2 = CAST(
        SYSUTCDATETIME() AT TIME ZONE 'UTC' AT TIME ZONE 'E. South America Standard Time'
        AS DATETIME2
    );

    IF EXISTS (
        SELECT 1
        FROM inserted i
        WHERE i.Status <> 'Cancelado'
          AND i.DataHora < @AgoraBrt
    )
    BEGIN
        RAISERROR('Não é permitido agendar em data ou horário no passado.', 16, 1);
        ROLLBACK TRANSACTION;
        RETURN;
    END;

    IF EXISTS (
        SELECT 1
        FROM inserted i
        INNER JOIN dbo.Agendamento a
            ON a.BarbeiroId = i.BarbeiroId
           AND a.AgendamentoId <> i.AgendamentoId
           AND a.Status <> 'Cancelado'
           AND CAST(a.DataHora AS DATE) = CAST(i.DataHora AS DATE)
           AND DATEPART(HOUR, a.DataHora) = DATEPART(HOUR, i.DataHora)
           AND DATEPART(MINUTE, a.DataHora) = DATEPART(MINUTE, i.DataHora)
        WHERE i.Status <> 'Cancelado'
    )
    BEGIN
        RAISERROR('O barbeiro já possui um agendamento neste horário.', 16, 1);
        ROLLBACK TRANSACTION;
        RETURN;
    END;
END;");

            migrationBuilder.Sql(@"
CREATE OR ALTER PROCEDURE dbo.sp_CriarAgendamento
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

    DECLARE @AgoraBrt DATETIME2 = CAST(
        SYSUTCDATETIME() AT TIME ZONE 'UTC' AT TIME ZONE 'E. South America Standard Time'
        AS DATETIME2
    );

    IF EXISTS (
        SELECT 1
        FROM dbo.Agendamento
        WHERE BarbeiroId = @BarbeiroId
          AND CAST(DataHora AS DATE) = CAST(@DataHora AS DATE)
          AND DATEPART(HOUR, DataHora) = DATEPART(HOUR, @DataHora)
          AND DATEPART(MINUTE, DataHora) = DATEPART(MINUTE, @DataHora)
          AND Status <> 'Cancelado'
    )
    BEGIN
        RAISERROR('O barbeiro já possui um agendamento neste horário.', 16, 1);
        RETURN;
    END;

    INSERT INTO dbo.Agendamento (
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
        @AgoraBrt
    );

    SELECT CAST(SCOPE_IDENTITY() AS INT) AS Id;
END;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
CREATE OR ALTER TRIGGER dbo.trg_ValidaAgendamento
ON dbo.Agendamento
AFTER INSERT, UPDATE
AS
BEGIN
    SET NOCOUNT ON;

    IF EXISTS (
        SELECT 1
        FROM inserted i
        WHERE i.Status <> 'Cancelado'
          AND i.DataHora < GETDATE()
    )
    BEGIN
        RAISERROR('Não é permitido agendar em data ou horário no passado.', 16, 1);
        ROLLBACK TRANSACTION;
        RETURN;
    END;

    IF EXISTS (
        SELECT 1
        FROM inserted i
        INNER JOIN dbo.Agendamento a
            ON a.BarbeiroId = i.BarbeiroId
           AND a.AgendamentoId <> i.AgendamentoId
           AND a.Status <> 'Cancelado'
           AND CAST(a.DataHora AS DATE) = CAST(i.DataHora AS DATE)
           AND DATEPART(HOUR, a.DataHora) = DATEPART(HOUR, i.DataHora)
           AND DATEPART(MINUTE, a.DataHora) = DATEPART(MINUTE, i.DataHora)
        WHERE i.Status <> 'Cancelado'
    )
    BEGIN
        RAISERROR('O barbeiro já possui um agendamento neste horário.', 16, 1);
        ROLLBACK TRANSACTION;
        RETURN;
    END;
END;");

            migrationBuilder.Sql(@"
CREATE OR ALTER PROCEDURE dbo.sp_CriarAgendamento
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
        FROM dbo.Agendamento
        WHERE BarbeiroId = @BarbeiroId
          AND CAST(DataHora AS DATE) = CAST(@DataHora AS DATE)
          AND DATEPART(HOUR, DataHora) = DATEPART(HOUR, @DataHora)
          AND DATEPART(MINUTE, DataHora) = DATEPART(MINUTE, @DataHora)
          AND Status <> 'Cancelado'
    )
    BEGIN
        RAISERROR('O barbeiro já possui um agendamento neste horário.', 16, 1);
        RETURN;
    END;

    INSERT INTO dbo.Agendamento (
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
END;");
        }
    }
}