using StackExchange.Redis;

namespace StudentFeeLedger.Api.Infrastructure.Caching;

/// <summary>
/// Lazily manages the Redis multiplexer and isolates connection failures
/// so the application always falls back to PostgreSQL when Redis is unavailable.
/// </summary>
public sealed class RedisConnectionProvider : IDisposable
{
    private readonly string _connectionString;
    private readonly ILogger<RedisConnectionProvider> _logger;
    private readonly object _sync = new();
    private IConnectionMultiplexer? _multiplexer;

    public RedisConnectionProvider(string connectionString, ILogger<RedisConnectionProvider> logger)
    {
        _connectionString = connectionString;
        _logger = logger;
    }

    public IConnectionMultiplexer? TryGetConnection()
    {
        if (string.IsNullOrWhiteSpace(_connectionString))
        {
            return null;
        }

        if (_multiplexer is { IsConnected: true })
        {
            return _multiplexer;
        }

        lock (_sync)
        {
            if (_multiplexer is { IsConnected: true })
            {
                return _multiplexer;
            }

            try
            {
                _multiplexer?.Dispose();
                var options = ConfigurationOptions.Parse(_connectionString);
                options.AbortOnConnectFail = false;
                options.ConnectTimeout = 500;
                options.SyncTimeout = 500;
                options.AsyncTimeout = 500;
                options.ConnectRetry = 1;
                _multiplexer = ConnectionMultiplexer.Connect(options);
                return _multiplexer;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Redis connection unavailable; continuing with PostgreSQL fallback.");
                return null;
            }
        }
    }

    public void Dispose()
    {
        _multiplexer?.Dispose();
    }
}
