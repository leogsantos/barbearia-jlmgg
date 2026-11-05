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
    /// Registra os serviços do Core compartilhados pela Web e pela API.
    /// </summary>
    public static IServiceCollection AddBarberShopServices(this IServiceCollection services, IConfiguration configuration)
    {
        // Os testes substituem o relógio para controlar datas e vencimentos.
        services.TryAddSingleton<TimeProvider>(TimeProvider.System);
        // Serviços com DbContext acompanham o escopo da requisição.
        services.AddScoped<IPasswordHasher<Usuario>, PasswordHasher<Usuario>>();
        services.AddScoped<IAuthService, AuthService>();
        services.Configure<SmtpOptions>(configuration.GetSection("Smtp"));
        // A interface permite capturar os e-mails nos testes sem enviá-los externamente.
        services.AddTransient<IEmailSender, SmtpEmailSender>();
        services.AddScoped<IAgendamentoService, AgendamentoService>();
        services.AddScoped<AdministracaoService>();
        return services;
    }
}
