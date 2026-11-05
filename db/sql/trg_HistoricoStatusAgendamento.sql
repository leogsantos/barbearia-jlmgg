CREATE OR ALTER TRIGGER trg_HistoricoStatusAgendamento
ON Agendamento
AFTER UPDATE
AS
BEGIN
    SET NOCOUNT ON;

    -- Verifica se a coluna Status foi alterada na atualização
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
GO
