CREATE OR ALTER TRIGGER trg_ValidaAgendamento
ON Agendamento
AFTER INSERT, UPDATE
AS
BEGIN
    SET NOCOUNT ON;

    -- Obtém a data e hora atual exata no fuso horário de Brasília
    DECLARE @AgoraBrasilia DATETIME2 = CAST(SYSUTCDATETIME() AT TIME ZONE 'UTC' AT TIME ZONE 'E. South America Standard Time' AS DATETIME2);

    -- 1. Verifica data no passado (apenas em INSERT ou se a DataHora foi alterada no UPDATE)
    IF EXISTS (
        SELECT 1 
        FROM inserted i
        LEFT JOIN deleted d ON i.AgendamentoId = d.AgendamentoId
        WHERE i.DataHora < @AgoraBrasilia
          AND (d.AgendamentoId IS NULL OR i.DataHora <> d.DataHora)
          AND i.Status <> 'Cancelado'
    )
    BEGIN
        RAISERROR('Erro no Trigger: Não é permitido realizar ou reagendar para datas ou horários no passado.', 16, 1);
        ROLLBACK TRANSACTION;
        RETURN;
    END

    -- 2. Verifica conflito de horário para o mesmo barbeiro (ignorando agendamentos cancelados)
    IF EXISTS (
        SELECT 1 
        FROM Agendamento a
        INNER JOIN inserted i ON a.BarbeiroId = i.BarbeiroId AND a.DataHora = i.DataHora
        WHERE a.AgendamentoId <> i.AgendamentoId
          AND a.Status <> 'Cancelado'
          AND i.Status <> 'Cancelado'
    )
    BEGIN
        RAISERROR('Erro no Trigger: O barbeiro já possui um agendamento ativo neste horário exato.', 16, 1);
        ROLLBACK TRANSACTION;
        RETURN;
    END
END
GO
