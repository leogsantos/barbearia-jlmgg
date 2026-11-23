CREATE OR ALTER TRIGGER trg_ValidaAgendamento
ON Agendamento
AFTER INSERT
AS
BEGIN
    SET NOCOUNT ON;

    -- 1. Verifica se existe algum agendamento com data no passado
    IF EXISTS (
        SELECT 1 
        FROM inserted i 
        WHERE i.DataHora < GETDATE()
    )
    BEGIN
        RAISERROR('Erro no Trigger: Não é permitido realizar agendamentos para datas ou horários no passado.', 16, 1);
        ROLLBACK TRANSACTION;
        RETURN;
    END

    -- 2. Verifica se o barbeiro já possui agendamento ativo no mesmo horário (conflito)
    IF EXISTS (
        SELECT 1 
        FROM Agendamento a
        INNER JOIN inserted i 
            ON a.BarbeiroId = i.BarbeiroId 
           AND a.DataHora = i.DataHora
        WHERE a.AgendamentoId <> i.AgendamentoId
          AND a.Status <> 'Cancelado'
          AND i.Status <> 'Cancelado'
    )
    BEGIN
        RAISERROR('Erro no Trigger: O barbeiro já possui um agendamento confirmado neste horário exato.', 16, 1);
        ROLLBACK TRANSACTION;
        RETURN;
    END
END
GO
