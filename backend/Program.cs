using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using TecNM.Api.Core.Entities;
using TecNM.Api.Data;
using TecNM.Api.ExternalServices;
using TecNM.Api.Hubs;
using TecNM.Api.Modules.Auth;
using TecNM.Api.Modules.Cashier;
using TecNM.Api.Modules.BillingConcepts;
using TecNM.Api.Modules.Receipts;
using TecNM.Api.Modules.Students;
using TecNM.Api.Modules.AccountingPolicies;
using TecNM.Api.Modules.Dashboard;
using TecNM.Api.Modules.Reports;
using TecNM.Api.Modules.Debts;
using TecNM.Api.Modules.Employees;
using TecNM.Api.Modules.AcademicPeriods;
using TecNM.Api.Modules.Deposits;

const string FrontendCors = "Frontend";

LoadDotEnv();

var builder = WebApplication.CreateBuilder(args);
var configuration = builder.Configuration;

var connectionString = configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "Falta ConnectionStrings__DefaultConnection en la configuración.");
}

var secret = configuration["Jwt:SecretKey"];
if (string.IsNullOrWhiteSpace(secret) || Encoding.UTF8.GetByteCount(secret) < 32)
{
    throw new InvalidOperationException(
        "Jwt__SecretKey es obligatorio y debe contener al menos 32 bytes UTF-8.");
}

var issuer = configuration["Jwt:Issuer"];
var audience = configuration["Jwt:Audience"];
var lifetimeHours = configuration.GetValue<int?>("Jwt:LifetimeHours");
if (string.IsNullOrWhiteSpace(issuer) || string.IsNullOrWhiteSpace(audience) || lifetimeHours != 8)
{
    throw new InvalidOperationException(
        "Jwt:Issuer, Jwt:Audience y Jwt:LifetimeHours=8 son obligatorios.");
}

var allowedOrigin = configuration["Cors:AllowedOrigin"]?.TrimEnd('/');
if (string.IsNullOrWhiteSpace(allowedOrigin)
    || !Uri.TryCreate(allowedOrigin, UriKind.Absolute, out var originUri)
    || (originUri.Scheme != Uri.UriSchemeHttps && originUri.Scheme != Uri.UriSchemeHttp))
{
    throw new InvalidOperationException(
        "Cors__AllowedOrigin debe ser un origen HTTP o HTTPS absoluto.");
}

var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret));
var jwtSettings = new JwtSettings(issuer, audience, lifetimeHours.Value, signingKey);
var loginControlSettings = new LoginControlSettings(
    ApiKey: configuration["LoginControl:ApiKey"] ?? "tecnm_incomes_live_key_9f8a7b6c5d4e3f2a1b0c9d8e7f6a5b4c3d2e1f0a9b8c7d6e",
    RemoteLoginUrl: configuration["LoginControl:RemoteLoginUrl"] ?? string.Empty,
    ValidateUrl: configuration["LoginControl:ValidateUrl"] ?? string.Empty,
    DashboardPath: configuration["LoginControl:DashboardPath"] ?? "/dashboard");

// Presentation Layer (REST Controllers, OpenAPI/Swagger, SignalR Hub)
builder.Services.AddControllers();
builder.Services.AddSignalR();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "TecNM_Incomes API",
        Version = "v1",
        Description = "API RESTful interoperable para control de ingresos, recibos, adeudos, depósitos y catálogos institucionales (TecNM Campus Monclova)."
    });
});

// Persistence Layer (PostgreSQL / EF Core)
builder.Services.AddDbContext<TecNMDbContext>(options => options.UseNpgsql(connectionString));

// Business Logic & External Services Layer
builder.Services.AddHttpClient("LoginControl");
builder.Services.AddHttpClient<InterdepartmentalClient>();
builder.Services.AddSingleton(loginControlSettings);
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<CajaService>();
builder.Services.AddScoped<ConceptoCobroService>();
builder.Services.AddScoped<RecibosService>();
builder.Services.AddScoped<AlumnosService>();
builder.Services.AddScoped<PolizasService>();
builder.Services.AddScoped<DashboardService>();
builder.Services.AddScoped<ReportesService>();
builder.Services.AddScoped<AdeudosService>();
builder.Services.AddScoped<EmpleadosService>();
builder.Services.AddScoped<PeriodosService>();
builder.Services.AddScoped<DepositosService>();
builder.Services.AddScoped<PasswordHasher<User>>();
builder.Services.AddSingleton(jwtSettings);
builder.Services.AddCors(options => options.AddPolicy(FrontendCors, policy =>
    policy.WithOrigins(allowedOrigin, "http://localhost:6030", "http://localhost:5173", "https://localhost:6030", "https://localhost:5173")
          .AllowAnyHeader()
          .AllowAnyMethod()
          .AllowCredentials()));
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = issuer,
            ValidateAudience = true,
            ValidAudience = audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = signingKey,
            ValidateLifetime = true,
            RequireExpirationTime = true,
            RequireSignedTokens = true,
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            NameClaimType = "name",
            RoleClaimType = "role",
            ClockSkew = TimeSpan.Zero
        };
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                var token = context.Request.Cookies["auth_token"];
                if (string.IsNullOrEmpty(token))
                {
                    var accessToken = context.Request.Query["access_token"];
                    var path = context.HttpContext.Request.Path;
                    if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments("/hubs"))
                    {
                        token = accessToken;
                    }
                }

                if (string.IsNullOrEmpty(token))
                {
                    context.NoResult();
                }
                else
                {
                    context.Token = token;
                }

                return Task.CompletedTask;
            }
        };
    });
builder.Services.AddAuthorization();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}
app.UseSwagger();
app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint("/swagger/v1/swagger.json", "TecNM_Incomes API v1");
    options.RoutePrefix = "swagger";
});
app.UseCors(FrontendCors);
app.UseAuthentication();
app.UseAuthorization();
app.MapGet("/", () => Results.Ok(new
{
    sistema = "Sistema de Control de Caja Universitaria - TecNM Campus Monclova",
    estado = "Servidor Backend en línea y conectado a PostgreSQL 17",
    version = ".NET 10 Web API",
    swagger = "/swagger",
    signalRHub = "/hubs/incomes",
    endpointsDisponibles = new[]
    {
        "GET /api/health",
        "GET /swagger",
        "GET /api/auth/config",
        "POST /api/auth/federated/exchange",
        "POST /api/auth/federated/handshake",
        "GET /api/caja/conceptos",
        "GET /api/caja/alumnos/buscar?q=23050243",
        "GET /api/alumnos/{matricula}/validacion-externa"
    }
})).AllowAnonymous();

app.MapGet("/api/health", () => Results.Ok(new { status = "ok" })).AllowAnonymous();
app.MapControllers();
app.MapHub<IncomesHub>("/hubs/incomes");

app.Run();

static void LoadDotEnv()
{
    var searchDir = new DirectoryInfo(Directory.GetCurrentDirectory());
    DirectoryInfo? backendDir = null;

    if (File.Exists(Path.Combine(searchDir.FullName, "TecNM.Api.csproj")))
    {
        backendDir = searchDir;
    }
    else if (Directory.Exists(Path.Combine(searchDir.FullName, "backend")))
    {
        backendDir = new DirectoryInfo(Path.Combine(searchDir.FullName, "backend"));
    }
    else
    {
        var baseDir = new DirectoryInfo(AppContext.BaseDirectory);
        while (baseDir != null)
        {
            if (File.Exists(Path.Combine(baseDir.FullName, "TecNM.Api.csproj")))
            {
                backendDir = baseDir;
                break;
            }

            baseDir = baseDir.Parent;
        }
    }

    if (backendDir == null)
    {
        return;
    }

    var envPath = Path.Combine(backendDir.FullName, ".env");
    if (!File.Exists(envPath))
    {
        return;
    }

    foreach (var rawLine in File.ReadAllLines(envPath))
    {
        var line = rawLine.Trim();
        if (string.IsNullOrWhiteSpace(line) || line.StartsWith('#'))
        {
            continue;
        }

        var separatorIndex = line.IndexOf('=');
        if (separatorIndex <= 0)
        {
            continue;
        }

        var key = line[..separatorIndex].Trim();
        var value = line[(separatorIndex + 1)..].Trim().Trim('"', '\'');

        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable(key)))
        {
            Environment.SetEnvironmentVariable(key, value);
        }
    }
}
