using BarberShop.Authentication;
using BarberShop.Models;
using BarberShop.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace BarberShop;

public static class DependencyInjection
{
    /// <summary>
    /// Registra as mesmas regras para Web e API. Cada aplicação escolhe como recebe
    /// o pedido e devolve a resposta, mas usa estas implementações do Core.
    /// </summary>
    public static IServiceCollection AddBarberShopServices(this IServiceCollection services, IConfiguration configuration)
    {
        // O relógio não guarda dados da requisição. Nos testes ele é substituído
        // para verificar código expirado e datas passadas sem esperar o tempo real.
        services.TryAddSingleton<TimeProvider>(TimeProvider.System);
        // Os serviços que acessam o contexto são Scoped, assim como o DbContext:
        // cada requisição recebe seu conjunto de instâncias e de entidades rastreadas.
        services.AddScoped<IPasswordHasher<Usuario>, PasswordHasher<Usuario>>();
        services.AddScoped<IAuthService, AuthService>();
        services.Configure<SmtpOptions>(configuration.GetSection("Smtp"));
        // O envio depende de uma interface. A aplicação usa SMTP; os testes podem
        // capturar a mensagem sem enviar e-mail para uma pessoa ou servidor externo.
        services.AddTransient<IEmailSender, SmtpEmailSender>();
        services.AddScoped<IAgendamentoService, AgendamentoService>();
        services.AddScoped<AdministracaoService>();
        return services;
    }
}
