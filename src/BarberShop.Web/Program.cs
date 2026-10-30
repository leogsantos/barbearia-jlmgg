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

// A Web mantém MVC/Razor e autenticação por cookie. As regras do negócio são as
// mesmas registradas na API; o site não precisa fazer HTTP para chamar o próprio Core.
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
            // Um cliente já autenticado continua sem permissão de administrador.
            // Retornar 403 evita tratar falta de permissão como se fosse senha incorreta.
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await context.Response.WriteAsync("Acesso negado.");
        };
        options.Events.OnValidatePrincipal = async context =>
        {
            // O cookie pode continuar no navegador depois de uma mudança na conta.
            // A conferência no banco impede manter acesso após desativação, troca de
            // perfil ou redefinição de senha, mesmo que o cookie ainda não tenha expirado.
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

// O contexto é criado por requisição e descartado pelo contêiner de dependências.
// Não há uma instância global de DbContext compartilhada entre todos os usuários.
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.WebHost.UseStaticWebAssets();

var app = builder.Build();

// Aponta o logger para a pasta logs/ dentro da raiz do projeto
AppLogger.Init(app.Environment.ContentRootPath);

AppLogger.Info($"Ambiente: {app.Environment.EnvironmentName}");
var cs = new SqlConnectionStringBuilder(builder.Configuration.GetConnectionString("DefaultConnection"));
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
// Primeiro restaura a identidade do cookie; depois avalia os atributos de acesso.
app.UseAuthentication();
app.UseAuthorization();

// A raiz pertence à Home. O atributo Authorize envia o visitante ao login e
// permite que o usuário autenticado volte à agenda. Uma segunda rota vazia para
// Login faria o endereço gerado para Home/Index abrir o formulário outra vez.
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

AppLogger.Info("=== APLICAÇÃO PRONTA PARA RECEBER REQUISIÇÕES ===");

app.Run();

// A classe parcial permite iniciar a aplicação completa pela factory dos testes.
public partial class Program { }
