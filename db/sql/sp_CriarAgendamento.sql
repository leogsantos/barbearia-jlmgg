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
END;
GO
