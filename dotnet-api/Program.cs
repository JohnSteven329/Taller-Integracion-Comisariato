using System.Reflection;
using Comisariato.Api.Infrastructure;
using Comisariato.Api.Repositories;
using Comisariato.Api.Services;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.OpenApi.Models;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers()
    .ConfigureApiBehaviorOptions(options =>
    {
        options.InvalidModelStateResponseFactory = context =>
        {
            var logger = context.HttpContext.RequestServices
                .GetRequiredService<ILoggerFactory>()
                .CreateLogger("Validacion");
            var errores = context.ModelState
                .Where(kv => kv.Value?.Errors.Count > 0)
                .ToDictionary(
                    kv => kv.Key,
                    kv => kv.Value!.Errors.Select(e => e.ErrorMessage).ToArray());

            logger.LogError("Validación fallida en {Method} {Path}: {@Errores}",
                context.HttpContext.Request.Method,
                context.HttpContext.Request.Path,
                errores);

            var problem = new ValidationProblemDetails(context.ModelState)
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Validación fallida",
                Detail = "La solicitud contiene campos inválidos.",
                Instance = context.HttpContext.Request.Path,
                Type = "https://comisariato.local/errors/400"
            };
            return new BadRequestObjectResult(problem);
        };
    });

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Comisariato .NET API",
        Version = "v1",
        Description = "API REST del taller de integración sobre la BD Comisariato (PostgreSQL)."
    });

    var xmlFile = $"{Assembly.GetExecutingAssembly().GetName().Name}.xml";
    var xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFile);
    if (File.Exists(xmlPath))
    {
        options.IncludeXmlComments(xmlPath);
    }
});

builder.Services.AddProblemDetails();

var baseConnectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException(
        "Falta ConnectionStrings:DefaultConnection. Configure appsettings o la variable ConnectionStrings__DefaultConnection.");

// La cadena de conexión puede venir completa por variable de entorno.
// La sección NpgsqlPool fija explícitamente la política del pool para que no
// dependa de los valores por defecto de Npgsql ni de la cadena externa.
var pool = builder.Configuration.GetSection("NpgsqlPool");
var dataSourceSettings = new NpgsqlConnectionStringBuilder(baseConnectionString)
{
    Pooling = pool.GetValue("Pooling", true),
    MinPoolSize = pool.GetValue("MinimumPoolSize", 0),
    MaxPoolSize = pool.GetValue("MaximumPoolSize", 20),
    Timeout = pool.GetValue("ConnectionTimeoutSeconds", 10),
    ConnectionIdleLifetime = pool.GetValue("ConnectionIdleLifetimeSeconds", 240)
};

if (string.IsNullOrWhiteSpace(dataSourceSettings.ApplicationName))
{
    dataSourceSettings.ApplicationName = "Comisariato.Api";
}

builder.Services.AddSingleton(_ => new NpgsqlDataSourceBuilder(dataSourceSettings.ConnectionString).Build());
builder.Services.AddSingleton<DatabaseHealthCheck>();
builder.Services.AddHostedService<DatabaseConnectionValidator>();
builder.Services.AddHealthChecks()
    .AddCheck<DatabaseHealthCheck>("postgresql");

builder.Services.AddScoped<IVentaRepository, VentaRepository>();
builder.Services.AddScoped<IProductoRepository, ProductoRepository>();
builder.Services.AddScoped<IEmpleadoRepository, EmpleadoRepository>();

builder.Services.AddScoped<IVentaService, VentaService>();
builder.Services.AddScoped<IProductoService, ProductoService>();
builder.Services.AddScoped<IEmpleadoService, EmpleadoService>();

var app = builder.Build();

app.UseMiddleware<GlobalExceptionMiddleware>();

app.UseStaticFiles();

app.UseSwagger();
app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint("/swagger/v1/swagger.json", "Comisariato API v1");
    options.RoutePrefix = "swagger";
});

app.MapControllers();
app.MapHealthChecks("/health", new HealthCheckOptions
{
    ResponseWriter = async (context, report) =>
    {
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsJsonAsync(new
        {
            status = report.Status.ToString(),
            checks = report.Entries.Select(e => new
            {
                name = e.Key,
                status = e.Value.Status.ToString(),
                description = e.Value.Description,
                durationMs = e.Value.Duration.TotalMilliseconds
            })
        });
    }
});

app.Run();

/// <summary>Punto de entrada expuesto para las pruebas de integración.</summary>
public partial class Program
{
}