CREATE PROCEDURE sp_CriarAgendamento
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

    -- Regra: O barbeiro não pode ter dois agendamentos no mesmo horário
    IF EXISTS (
        SELECT 1 
        FROM Agendamento 
        WHERE BarbeiroId = @BarbeiroId 
          AND DataHora = @DataHora
    )
    BEGIN
        RAISERROR('O barbeiro já possui um agendamento neste horário.', 16, 1);
        RETURN;
    END

    -- Insere o agendamento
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
END
GO
