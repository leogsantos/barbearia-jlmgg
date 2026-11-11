using System.Net;
using System.Net.Mail;
using BarberShop.Utils;
using Microsoft.Extensions.Options;

namespace BarberShop.Authentication;

// O transporte fica atrás da interface para que testes capturem o e-mail sem
// enviar mensagens reais. Host, porta e credenciais vêm da configuração do ambiente.
public sealed class SmtpEmailSender(IOptions<SmtpOptions> options) : IEmailSender
{
    public async Task EnviarAsync(string destinatario, string assunto, string corpo, CancellationToken ct = default)
    {
        try
        {
            var config = options.Value;
            using var cliente = new SmtpClient(config.Host, config.Porta)
            {
                EnableSsl = config.HabilitarSsl,
                // Não reutilizamos silenciosamente a identidade Windows da máquina.
                UseDefaultCredentials = false,
                DeliveryMethod = SmtpDeliveryMethod.Network
            };
            if (!string.IsNullOrWhiteSpace(config.Usuario))
                cliente.Credentials = new NetworkCredential(config.Usuario, config.Senha);

            using var mensagem = new MailMessage(config.Remetente, destinatario, assunto, corpo)
            {
                IsBodyHtml = false
            };
            await cliente.SendMailAsync(mensagem, ct);
        }
        catch (Exception)
        {
            // Exceções do transporte podem incluir destinatário ou conteúdo. O log
            // identifica a operação, mas não grava o código, a senha nem o corpo do e-mail.
            AppLogger.Error("Falha no envio SMTP da recuperação de senha.");
            throw;
        }
        finally
        {
            AppLogger.Debug("Operação SMTP finalizada.");
        }
    }
}
