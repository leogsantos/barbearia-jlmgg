using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using BarberShop.Data;
using BarberShop.Utils;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication;
using System.Security.Claims;
using BarberShop;
using BarberShop.Authentication;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();
builder.Services.AddBarberShopServices(builder.Configuration);

builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.LogoutPath = "/Account/Logout";
        options.AccessDeniedPath = "/Account/Login";
        options.Events.OnRedirectToAccessDenied = async context =>
        {
            // Usuário sem permissão recebe 403, sem redirecionamento para o login.
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await context.Response.WriteAsync("Acesso negado.");
        };
        options.Events.OnValidatePrincipal = async context =>
        {
            // Revoga cookies após desativação, mudança de perfil ou troca de senha.
            if (!int.TryParse(context.Principal?.FindFirst("UsuarioId")?.Value, out var usuarioId))
            {
                context.RejectPrincipal();
                return;
            }
            var db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
            var usuario = await db.Usuarios.AsNoTracking().SingleOrDefaultAsync(u => u.UsuarioId == usuarioId, context.HttpContext.RequestAborted);
            if (usuario is null || !usuario.Ativo ||
                usuario.TipoUsuario != context.Principal?.FindFirst(ClaimTypes.Role)?.Value ||
                CredencialVersao.Gerar(usuario.Senha) != context.Principal?.FindFirst(CredencialVersao.ClaimType)?.Value)
            {
                context.RejectPrincipal();
                await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            }
        };
    });

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("RestrictedConnection")
        ?? builder.Configuration.GetConnectionString("DefaultConnection")));

builder.WebHost.UseStaticWebAssets();

var app = builder.Build();

// Aponta o logger para a pasta logs/ dentro da raiz do projeto
AppLogger.Init(app.Environment.ContentRootPath);

AppLogger.Info($"Ambiente: {app.Environment.EnvironmentName}");
var cs = new SqlConnectionStringBuilder(builder.Configuration.GetConnectionString("RestrictedConnection")
    ?? builder.Configuration.GetConnectionString("DefaultConnection"));
AppLogger.Info($"Banco de dados: {cs.DataSource} / {cs.InitialCatalog}");

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
    AppLogger.Info("Modo: PRODUÇÃO (HSTS habilitado)");
}
else
{
    AppLogger.Info("Modo: DESENVOLVIMENTO");
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

// Evita que uma rota vazia de login intercepte o retorno à Home.
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

AppLogger.Info("=== APLICAÇÃO PRONTA PARA RECEBER REQUISIÇÕES ===");

app.Run();

// Expõe o ponto de entrada aos testes de integração.
public partial class Program { }
