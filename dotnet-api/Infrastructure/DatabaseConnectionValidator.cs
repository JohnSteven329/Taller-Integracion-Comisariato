using Npgsql;

namespace Comisariato.Api.Infrastructure;

/// <summary>
/// Registra la configuración efectiva del pool y valida la conexión al arrancar.
/// En Npgsql no existe una "connection-test-query" configurable: el pool
/// descarta las conexiones rotas al obtenerlas y este chequeo SELECT 1 permite
/// detectar un arranque sin base de datos. No detiene la aplicación para que
/// /health pueda reportar el problema.
/// </summary>
public sealed class DatabaseConnectionValidator : IHostedService
{
    private static readonly TimeSpan ValidationTimeout = TimeSpan.FromSeconds(5);

    private readonly NpgsqlDataSource _dataSource;
    private readonly ILogger<DatabaseConnectionValidator> _logger;

    public DatabaseConnectionValidator(
        NpgsqlDataSource dataSource,
        ILogger<DatabaseConnectionValidator> logger)
    {
        _dataSource = dataSource;
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var settings = new NpgsqlConnectionStringBuilder(_dataSource.ConnectionString);

        _logger.LogInformation(
            "Pool PostgreSQL: Pooling={Pooling} MinPool={MinPool} MaxPool={MaxPool} " +
            "ConnectionTimeout={Timeout}s IdleLifetime={IdleLifetime}s ApplicationName={ApplicationName}",
            settings.Pooling,
            settings.MinPoolSize,
            settings.MaxPoolSize,
            settings.Timeout,
            settings.ConnectionIdleLifetime,
            settings.ApplicationName);

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(ValidationTimeout);

        try
        {
            await using var connection = await _dataSource.OpenConnectionAsync(timeout.Token);
            await using var command = new NpgsqlCommand("SELECT 1", connection);
            var result = await command.ExecuteScalarAsync(timeout.Token);

            _logger.LogInformation(
                "Validación inicial de conexión PostgreSQL correcta (SELECT 1 -> {Resultado}).",
                result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "No se pudo validar la conexión PostgreSQL durante el arranque. " +
                "La API seguirá disponible y /health reportará el estado.");
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
