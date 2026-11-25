CREATE OR ALTER PROCEDURE dbo.sp_AgendamentosPorBarbeiro
    @BarbeiroId INT,
    @Data DATE
AS
BEGIN
    SET NOCOUNT ON;

    SELECT 
        AgendamentoId,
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
    FROM dbo.Agendamento
    WHERE BarbeiroId = @BarbeiroId
      AND CAST(DataHora AS DATE) = @Data;
END
GO
