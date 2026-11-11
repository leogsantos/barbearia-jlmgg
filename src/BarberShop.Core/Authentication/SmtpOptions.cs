namespace BarberShop.Authentication;

public sealed class SmtpOptions
{
    // Estes padrões servem ao capturador local de desenvolvimento. Outros ambientes
    // devem definir o servidor e TLS; usuário e senha pertencem aos segredos do ambiente.
    public string Host { get; set; } = "localhost";
    public int Porta { get; set; } = 1025;
    public bool HabilitarSsl { get; set; }
    public string Remetente { get; set; } = "nao-responda@barbearia.local";
    public string? Usuario { get; set; }
    public string? Senha { get; set; }
}
