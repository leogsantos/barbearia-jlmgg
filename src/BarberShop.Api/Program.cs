using System.Security.Claims;
using System.Text;
using System.Text.Json.Serialization;
using BarberShop;
using BarberShop.Api;
using BarberShop.Api.Authentication;
using BarberShop.Authentication;
using BarberShop.Data;
using BarberShop.Models;
using BarberShop.Services;
using BarberShop.Utils;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<AppDbContext>((services, options) =>
    options.UseSqlServer(RestrictedDatabaseConnection.GetRequired(services.GetRequiredService<IConfiguration>())));
builder.Services.AddBarberShopServices(builder.Configuration);
// Rejeita campos extras que poderiam alterar preço, status ou perfil.
builder.Services.AddControllers()
    .AddJsonOptions(options => options.JsonSerializerOptions.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow);
builder.Services.Configure<ApiBehaviorOptions>(options =>
{
    // Validação e regras de negócio usam o mesmo formato de erro.
    options.SuppressMapClientErrors = true;
    options.InvalidModelStateResponseFactory = _ => new BadRequestObjectResult(new { erro = "Dados inválidos. Confira os campos obrigatórios e os formatos enviados." });
});
builder.Services.AddEndpointsApiExplorer();
// Rejeita configuração JWT incompleta antes de aceitar requisições.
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
            // Sem tolerância extra após a expiração.
            ClockSkew = TimeSpan.Zero,
            RoleClaimType = ClaimTypes.Role, NameClaimType = ClaimTypes.Name
        };
        bearer.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
                // Confere o estado atual para revogar tokens após mudanças na conta.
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
                // Responde 401 em JSON em vez de redirecionar para o login.
                context.HandleResponse();
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                context.Response.Headers.WWWAuthenticate = "Bearer";
                await context.Response.WriteAsJsonAsync(new { erro = "Autenticação necessária ou sessão expirada." });
            },
            OnForbidden = async context =>
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                await context.Response.WriteAsJsonAsync(new { erro = "Acesso negado." });
            }
        };
    });
builder.Services.AddAuthorization();

builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "BarberShop.Api", Version = "v1" });

    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Description = "Informe o token JWT no formato: Bearer {seu token}",
        Name = "Authorization",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT"
    });

    c.AddSecurityRequirement(document => new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecuritySchemeReference("Bearer", document),
            new List<string>()
        }
    });
});

// Flutter web (porta de dev diferente da Api) precisa de CORS; só em Development
builder.Services.AddCors(o => o.AddPolicy("Dev", p => p.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();
RestrictedDatabaseConnection.GetRequired(app.Configuration);
AppLogger.Init(app.Environment.ContentRootPath);

// Traduz falhas do Core para o contrato HTTP.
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
        // Detalhes técnicos ficam somente no log.
        AppLogger.Error("Falha inesperada na API.", ex);
        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        await context.Response.WriteAsJsonAsync(new { erro = "Não foi possível concluir a operação." });
    }
    finally { AppLogger.Debug("Requisição da API finalizada."); }
});

app.UseStatusCodePages(async statusContext =>
{
    // Mantém o formato de erro nas falhas de roteamento e conteúdo.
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
    var adminConnection = app.Configuration.GetConnectionString("DefaultConnection");
    if (string.IsNullOrWhiteSpace(adminConnection))
        throw new InvalidOperationException("Configure ConnectionStrings:DefaultConnection para migrations e seed.");
    if (string.Equals(new SqlConnectionStringBuilder(adminConnection).UserID, "barber_app_user", StringComparison.OrdinalIgnoreCase))
        throw new InvalidOperationException("DefaultConnection deve usar uma conta administrativa para migrations e seed.");

    using var scope = app.Services.CreateScope();
    var options = new DbContextOptionsBuilder<AppDbContext>()
        .UseSqlServer(adminConnection).Options;
    await using var db = new AppDbContext(options);
    var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<Usuario>>();
    await DbInitializer.Initialize(db, hasher, app.Configuration);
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

app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapGet("/health", () => Results.Ok(new { status = "ok" })).AllowAnonymous();
app.Run();

// Expõe o ponto de entrada aos testes de integração.
public partial class Program { }
