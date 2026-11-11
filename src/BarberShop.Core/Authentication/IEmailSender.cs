namespace BarberShop.Authentication;

// A implementação de teste captura a mensagem; a de desenvolvimento a entrega
// ao SMTP configurado. Nenhuma delas deve registrar códigos ou corpo em logs.
public interface IEmailSender
{
    Task EnviarAsync(string destinatario, string assunto, string corpo, CancellationToken ct = default);
}
