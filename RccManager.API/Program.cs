using Microsoft.OpenApi.Models;
using RccManager.Application.DI;
using RccManager.Application.Mapper;
using AutoMapper;
using RccManager.Infra.Context;
using Microsoft.EntityFrameworkCore;
using FluentValidation.AspNetCore;
using System.Reflection;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using Microsoft.AspNetCore.Authentication.Cookies;
using RccManager.Service.MQ;
using Microsoft.Extensions.Options;
using System.Net.Http.Headers;
using RccManager.Domain.Interfaces.Services;
using RccManager.Service.Services;
using RccManager.Service.Hubs;
using Microsoft.Extensions.FileProviders;
using System;
using Hangfire;
using RccManager.API.Filter;
using RccManager.Service.Job;
using Microsoft.AspNetCore.HttpOverrides;
using System.Net;

var builder = WebApplication.CreateBuilder(args);

builder.Logging.AddFilter("Microsoft.EntityFrameworkCore", LogLevel.Warning);

var redisHost = Environment.GetEnvironmentVariable("RedisHost");
var redisPort = Environment.GetEnvironmentVariable("RedisPort");
var apiKeyEvolutionAPI = Environment.GetEnvironmentVariable("ApiKeyEvolutionApi");

builder.Services.AddStackExchangeRedisCache(o =>
{
    o.InstanceName = "instance";
    o.Configuration = $"{redisHost}:{redisPort}";
});

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders =
        ForwardedHeaders.XForwardedFor |
        ForwardedHeaders.XForwardedProto;

    options.KnownProxies.Add(
        IPAddress.Parse("172.18.0.12")
    );
});

builder.Services.AddHttpClient<IWhatsAppService, WhatsAppService>(client =>
{
    client.BaseAddress = new Uri("https://evolutionapi.kerigma-eventos.online");
    client.DefaultRequestHeaders.Add("apikey", $"{apiKeyEvolutionAPI}");
});

builder.Services.AddControllers()
    .AddNewtonsoftJson(options =>
        options.SerializerSettings.ReferenceLoopHandling =
            Newtonsoft.Json.ReferenceLoopHandling.Ignore)
    .AddFluentValidation(options =>
    {
        options.ImplicitlyValidateChildProperties = true;
        options.ImplicitlyValidateRootCollectionElements = true;
        options.RegisterValidatorsFromAssembly(Assembly.GetExecutingAssembly());
    });

builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "RCCManager.API",
        Version = "v1"
    });
});

builder.Services.AddCors(options =>
{
    options.AddPolicy("AppCors", policy =>
    {
        policy
            .WithOrigins(
                "https://www.kerigma-eventos.online",
                "https://checkin.kerigma-eventos.online",
                "https://gerenciador.kerigma-eventos.online",
                "https://gerenciador.auxiliadoraonline.com.br",
                "http://localhost:4200",
                "https://eventos.auxiliadoraonline.com.br",
                "http://localhost:4300",
                "http://192.168.15.5:4200",
                "http://161.35.255.131:32597"
            )
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials();
            // REMOVA AllowCredentials por enquanto
    });
});

builder.Services.AddSignalR();

ConfigureService.ConfigureDependenciesService(builder.Services);
ConfigureRepository.ConfigureDependenciesRepository(builder.Services);
ConfigureAppDbContext(builder);

void ConfigureAppDbContext(WebApplicationBuilder builder)
{
    var server = Environment.GetEnvironmentVariable("DbServer");
    var port = Environment.GetEnvironmentVariable("DbPort");
    var user = Environment.GetEnvironmentVariable("DbUser");
    var password = Environment.GetEnvironmentVariable("Password");
    var database = Environment.GetEnvironmentVariable("Database");
    var development = Environment.GetEnvironmentVariable("Development");

    var connectionString = string.Empty;

    if (development == "True")
        connectionString = @"Data Source=(localdb)\MSSQLLocalDB;Initial Catalog=SolucaoDB;";
    else
        connectionString =
            $"Server={server}, {port};Initial Catalog={database};User ID={user};Password={password}";

    builder.Services.AddDbContext<AppDbContext>(options =>
    {
        options.UseSqlServer(connectionString);
        options.EnableSensitiveDataLogging();
        options.EnableDetailedErrors(false);
        options.EnableSensitiveDataLogging(false);
        options.ConfigureWarnings(w =>
            w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.RelationalEventId.CommandExecuted));
    });
}

var connectionString = GetConnectionString();

builder.Services.AddHangfire(config =>
    config.UseSqlServerStorage(connectionString)
);

builder.Services.AddHangfireServer();

// AutoMapper
var config = new MapperConfiguration(cfg =>
{
    cfg.AddProfile(new DtoToEntityProfile());
    cfg.AddProfile(new EntityToDtoProfile());
});

IMapper mapper = config.CreateMapper();
builder.Services.AddSingleton(mapper);

var configurationKey = Environment.GetEnvironmentVariable("KeyMD5");
var key = Encoding.ASCII.GetBytes(configurationKey);

builder.Services.AddAuthentication(x =>
{
    x.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    x.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddCookie(m =>
{
    m.SlidingExpiration = true;
    m.ExpireTimeSpan = TimeSpan.FromMinutes(120);
})
.AddJwtBearer(x =>
{
    x.RequireHttpsMetadata = false;
    x.SaveToken = true;
    x.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(key),
        ValidateIssuer = false,
        ValidateAudience = false
    };
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddSingleton<EmailQueueProducer>();
builder.Services.AddSingleton<WhatsAppProducer>();


var UrlAsaas = Environment.GetEnvironmentVariable("UrlAsaas");
var AccessToken = Environment.GetEnvironmentVariable("AccessToken");

builder.Services.AddHttpClient("asaas", (sp, client) =>
{
    client.BaseAddress = new Uri(UrlAsaas);
    client.DefaultRequestHeaders.Add("access_token", AccessToken);
    client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
});

// Background service
builder.Services.AddHostedService<RabbitMQEmailConsumer>();
builder.Services.AddHostedService<WhatsAppConsumer>();


builder.Services.AddScoped<IAsaasClient, AsaasClient>();
builder.Services.AddScoped<IPagamentoAsaasService, PagamentoAsaasService>();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "RccManager.API v1"));
}

app.UseHttpsRedirection();

var qrCodePath = Path.Combine(Directory.GetCurrentDirectory(), "qrcodes");

if (!Directory.Exists(qrCodePath))
{
    Directory.CreateDirectory(qrCodePath);
}

app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(
        Path.Combine(Directory.GetCurrentDirectory(), "qrcodes")),
    RequestPath = "/qrcodes"
});

app.UseRouting();

app.UseHangfireDashboard("/hangfire", new DashboardOptions
{
    Authorization = new[] { new HangfireAuthorizationFilter() }
});

app.UseCors("AppCors");

app.UseAuthentication();
app.UseAuthorization();

app.UseForwardedHeaders();

app.Use(async (context, next) =>
{
    var inicio = DateTime.UtcNow;
    var cronometro = System.Diagnostics.Stopwatch.StartNew();

    try
    {
        await next();
    }
    catch (Exception ex)
    {
        Console.WriteLine($"ERRO NA REQUISIÇÃO: {ex.Message}");

        throw;
    }
    finally
    {
        cronometro.Stop();

        var brasilHora = inicio.AddHours(-3);

        var ip = context.Connection.RemoteIpAddress?.ToString()
                 ?? "IP desconhecido";

        // Remove o prefixo IPv4 mapeado em IPv6
        if (ip.StartsWith("::ffff:"))
            ip = ip.Replace("::ffff:", "");

        var metodo = context.Request.Method;
        var caminho = context.Request.Path;
        var query = context.Request.QueryString;
        var status = context.Response.StatusCode;
        var tempo = cronometro.ElapsedMilliseconds;

        var userAgent = context.Request.Headers["User-Agent"].ToString();

        var mensagem =
            $"[{brasilHora:yyyy-MM-dd HH:mm:ss}] " +
            $"IP: {ip} | " +
            $"{metodo} {caminho}{query} | " +
            $"Status: {status} | " +
            $"Tempo: {tempo}ms | " +
            $"User-Agent: {userAgent}";

        if (status >= 500)
        {
            Console.ForegroundColor = ConsoleColor.Red;
        }
        else if (status >= 400)
        {
            Console.ForegroundColor = ConsoleColor.Yellow;
        }
        else if (tempo >= 3000)
        {
            Console.ForegroundColor = ConsoleColor.DarkYellow;
        }
        else
        {
            Console.ForegroundColor = ConsoleColor.Green;
        }

        Console.WriteLine(mensagem);

        Console.ResetColor();
    }
});

app.MapControllers();
app.MapHub<CheckinHub>("/hub/checkin");

RecurringJob.AddOrUpdate<IEventoService>(
    "verificar-inscricoes-pendentes",
    x => x.VerificaInscricoesPendentes(),
    Cron.HourInterval(1)
);

RecurringJob.AddOrUpdate<LiberarRecebimentoCartaoJob>(
    "LiberarRecebimentoCartao",
    job => job.Execute(),
    "0 4 * * *");

// RecurringJob.AddOrUpdate<IGrupoOracaoService>(
//     "import-csv",
//     x => x.ImportCSV(),
//     Cron.Daily(4)
// );

app.Run();



string GetConnectionString()
{
    var server = Environment.GetEnvironmentVariable("DbServer");
    var port = Environment.GetEnvironmentVariable("DbPort");
    var user = Environment.GetEnvironmentVariable("DbUser");
    var password = Environment.GetEnvironmentVariable("Password");
    var database = Environment.GetEnvironmentVariable("Database");
    var development = Environment.GetEnvironmentVariable("Development");

    if (development == "True")
        return @"Data Source=(localdb)\MSSQLLocalDB;Initial Catalog=SolucaoDB;";

    return $"Server={server},{port};Initial Catalog={database};User ID={user};Password={password}";
}


