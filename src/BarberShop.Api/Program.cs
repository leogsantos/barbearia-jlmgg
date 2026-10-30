using System.Security.Claims;
using System.Text;
using System.Text.Json.Serialization;
using BarberShop;
using BarberShop.Api.Authentication;
using BarberShop.Authentication;
using BarberShop.Data;
using BarberShop.Services;
using BarberShop.Utils;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

// O contexto usa SQL Server na aplicação. Os testes substituem esse registro por
// SQLite, sem mudar os controllers nem a implementação dos serviços compartilhados.
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));
builder.Services.AddBarberShopServices(builder.Configuration);
// O DTO define exatamente o que o consumidor pode enviar. Campos extras geram 400:
// um app não consegue incluir preço, status ou perfil fora do contrato da operação.
builder.Services.AddControllers()
    .AddJsonOptions(options => options.JsonSerializerOptions.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow);
builder.Services.Configure<ApiBehaviorOptions>(options =>
{
    // Mantém um único formato de erro, inclusive quando a validação acontece
    // antes de o método do controller ser chamado pelo ASP.NET.
    options.SuppressMapClientErrors = true;
    options.InvalidModelStateResponseFactory = _ => new BadRequestObjectResult(new { erro = "Dados inválidos. Confira os campos obrigatórios e os formatos enviados." });
});
builder.Services.AddEndpointsApiExplorer();
// A chave vem de Jwt__Key, fora do código versionado. A validação na inicialização
// evita descobrir uma configuração incompleta só no primeiro pedido de login.
builder.Services.AddOptions<JwtOptions>().BindConfiguration("Jwt")
    .Validate(options => Encoding.UTF8.GetByteCount(options.Key) >= 32, "Defina Jwt__Key no ambiente, com pelo menos 32 bytes.")
    .Validate(options => !string.IsNullOrWhiteSpace(options.Issuer) && !string.IsNullOrWhiteSpace(options.Audience), "Configure emissor e público do JWT.")
    .Validate(options => options.ExpirationMinutes is > 0 and <= 1440, "A validade JWT deve estar entre 1 e 1440 minutos.")
    .ValidateOnStart();
builder.Services.AddScoped<JwtTokenService>();
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<IOptions<JwtOptions>>((bearer, jwt) =>
    {
        var options = jwt.Value;
        bearer.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true, ValidIssuer = options.Issuer,
            ValidateAudience = true, ValidAudience = options.Audience,
            ValidateLifetime = true, ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(options.Key)),
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            // Não acrescenta a tolerância padrão do framework ao vencimento informado.
            ClockSkew = TimeSpan.Zero,
            RoleClaimType = ClaimTypes.Role, NameClaimType = ClaimTypes.Name
        };
        bearer.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
                // Assinatura válida prova que o token foi emitido pelo servidor, mas a
                // conta pode ter sido desativada ou alterada depois. A consulta abaixo
                // revoga o acesso já no próximo pedido, sem esperar o JWT vencer.
                if (!int.TryParse(context.Principal?.FindFirst("UsuarioId")?.Value, out var usuarioId))
                {
                    context.Fail("Identidade inválida.");
                    return;
                }
                var db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
                var usuario = await db.Usuarios.AsNoTracking().SingleOrDefaultAsync(u => u.UsuarioId == usuarioId, context.HttpContext.RequestAborted);
                if (usuario is null || !usuario.Ativo ||
                    usuario.TipoUsuario != context.Principal?.FindFirst(ClaimTypes.Role)?.Value ||
                    CredencialVersao.Gerar(usuario.Senha) != context.Principal?.FindFirst(CredencialVersao.ClaimType)?.Value)
                    context.Fail("Sessão inválida. Faça login novamente.");
            },
            OnChallenge = async context =>
            {
                // Na API a falta de login é uma resposta JSON 401. O app não deve
                // receber a página HTML de login que o site usa na autenticação por cookie.
                context.HandleResponse();
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                context.Response.Headers.WWWAuthenticate = "Bearer";
                await context.Response.WriteAsJsonAsync(new { erro = "Autenticação necessária ou sessão expirada." });
            },
            OnForbidden = async context =>
            {
                // O token foi aceito, mas o perfil não autoriza a ação solicitada.
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                await context.Response.WriteAsJsonAsync(new { erro = "Acesso negado." });
            }
        };
    });
builder.Services.AddAuthorization();

builder.Services.AddSwaggerGen();

// Flutter web (porta de dev diferente da Api) precisa de CORS; só em Development
builder.Services.AddCors(o => o.AddPolicy("Dev", p => p.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();
AppLogger.Init(app.Environment.ContentRootPath);

// Concentra a tradução das falhas do Core para HTTP. Os serviços continuam sem
// depender de ControllerBase, JsonResult ou qualquer detalhe da aplicação Web.
app.Use(async (context, next) =>
{
    try { await next(context); }
    catch (RegraNegocioException ex) when (!context.Response.HasStarted)
    {
        context.Response.StatusCode = ex.StatusCode;
        await context.Response.WriteAsJsonAsync(new { erro = ex.Message });
    }
    catch (Exception ex) when (!context.Response.HasStarted && !context.RequestAborted.IsCancellationRequested)
    {
        // O detalhe técnico fica no log. A resposta não revela SQL, stack trace ou
        // informações de configuração para quem fez a requisição.
        AppLogger.Error("Falha inesperada na API.", ex);
        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        await context.Response.WriteAsJsonAsync(new { erro = "Não foi possível concluir a operação." });
    }
    finally { AppLogger.Debug("Requisição da API finalizada."); }
});

app.UseStatusCodePages(async statusContext =>
{
    // Também cobre erros de roteamento e de tipo de conteúdo, que não passam
    // pelos métodos dos controllers: por exemplo, rota inexistente ou texto no lugar de JSON.
    var response = statusContext.HttpContext.Response;
    var mensagem = response.StatusCode switch
    {
        404 => "Recurso não encontrado.",
        405 => "Método HTTP não permitido.",
        415 => "Envie o conteúdo no formato application/json.",
        _ => "Não foi possível concluir a requisição."
    };
    await response.WriteAsJsonAsync(new { erro = mensagem });
});

if (app.Environment.IsDevelopment() && app.Configuration.GetValue("Database:ApplyMigrations", true))
{
    // Mantém o fluxo do setup do grupo. Essa execução altera o schema do banco
    // configurado; os testes usam outro ambiente e não entram neste bloco.
    using var scope = app.Services.CreateScope();
    scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.Migrate();
}

// O preflight do Flutter é atendido antes da autenticação. Desligar as migrations
// no ambiente local não desliga o CORS nem a documentação da API.
app.UseRouting();
if (app.Environment.IsDevelopment())
{
    app.UseCors("Dev");
    app.UseSwagger();
    app.UseSwaggerUI();
}

// A identidade precisa ser montada antes de avaliar [Authorize] e as roles.
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapGet("/health", () => Results.Ok(new { status = "ok" })).AllowAnonymous();
app.Run();

// Dá ao WebApplicationFactory acesso ao ponto de entrada nos testes de integração.
public partial class Program { }
