using BarberShop.Api;
using BarberShop.Data;
using BarberShop.Models;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using System.Text;

var builder = WebApplication.CreateBuilder(args);

// 1. A aplicação no dia a dia (controllers, serviços) usa a conexão RESTRITA (menor privilégio)
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("RestrictedConnection")));

builder.Services.AddScoped<IPasswordHasher<Usuario>, PasswordHasher<Usuario>>();

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();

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

var jwtSecret = builder.Configuration["JwtSettings:Secret"]
    ?? throw new InvalidOperationException("JwtSettings:Secret não configurado.");
var key = Encoding.UTF8.GetBytes(jwtSecret);

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        RoleClaimType = System.Security.Claims.ClaimTypes.Role,
        ValidIssuer = builder.Configuration["JwtSettings:Issuer"] ?? "BarberShopApi",
        ValidAudience = builder.Configuration["JwtSettings:Audience"] ?? "BarberShopMobileApp",
        IssuerSigningKey = new SymmetricSecurityKey(key)
    };
});

builder.Services.AddAuthorization();
builder.Services.AddCors(o => o.AddPolicy("Dev", p => p.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();

app.UseExceptionHandler(handler => handler.Run(context =>
    context.Response.WriteAsJsonAsync(new { erro = "Erro interno. Tente novamente." })));

app.UseAuthentication();
app.UseAuthorization();

if (app.Environment.IsDevelopment())
{
    // 2. Bloco de inicialização/migração executado com privilégios de ADMIN (DefaultConnection / sa)
    try
    {
        var adminConnectionString = builder.Configuration.GetConnectionString("DefaultConnection");
        
        var optionsBuilder = new DbContextOptionsBuilder<AppDbContext>();
        optionsBuilder.UseSqlServer(adminConnectionString);

        using (var adminContext = new AppDbContext(optionsBuilder.Options))
        {
            // Garante que o banco e migrações rodam com o admin, caso queira o Migrate automático aqui:
            // await adminContext.Database.MigrateAsync();

            var passwordHasher = new PasswordHasher<Usuario>(); // ou obtido via Activator/instância
            await DbInitializer.Initialize(adminContext, passwordHasher, builder.Configuration);
        }
    }
    catch (Exception ex)
    {
        var logger = app.Services.GetRequiredService<ILogger<Program>>();
        logger.LogError(ex, "Ocorreu um erro ao popular o banco de dados inicial com o usuário admin.");
    }

    app.UseCors("Dev");
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.MapControllers();
app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

app.Run();