CREATE OR ALTER TRIGGER trg_ValidaAgendamento
ON Agendamento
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
        LEFT JOIN deleted d ON d.AgendamentoId = i.AgendamentoId
        WHERE i.Status <> 'Cancelado'
          AND i.DataHora < @AgoraBrt
          -- Só valida a data quando ela é nova ou mudou: atualizar um atendimento passado é permitido.
          AND (d.AgendamentoId IS NULL OR i.DataHora <> d.DataHora)
    )
    BEGIN
        RAISERROR('Não é permitido agendar em data ou horário no passado.', 16, 1);
        ROLLBACK TRANSACTION;
        RETURN;
    END

    IF EXISTS (
        SELECT 1
        FROM inserted i
        INNER JOIN Agendamento a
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
    END
END
GO