using Microsoft.Extensions.Configuration;
using StackExchange.Redis;

namespace SeatHold.Infrastructure.Holds;

/// <summary>
/// Provides access to the optional Redis multiplexer resolved lazily from configuration.
/// </summary>
public interface IRedisConnectionAccessor
{
    IConnectionMultiplexer? Connection { get; }
}

internal sealed class RedisConnectionAccessor : IRedisConnectionAccessor, IDisposable
{
    public IConnectionMultiplexer? Connection { get; }

    public RedisConnectionAccessor(IConfiguration configuration)
    {
        var redisConnectionString = configuration.GetConnectionString("Redis");
        if (!string.IsNullOrWhiteSpace(redisConnectionString))
        {
            Connection = ConnectionMultiplexer.Connect(ParseRedisConfiguration(redisConnectionString));
        }
    }

    public void Dispose() => Connection?.Dispose();

    private static ConfigurationOptions ParseRedisConfiguration(string connectionString)
    {
        var trimmed = connectionString.Trim();
        if ((trimmed.StartsWith("redis://", StringComparison.OrdinalIgnoreCase) ||
             trimmed.StartsWith("rediss://", StringComparison.OrdinalIgnoreCase)) &&
            Uri.TryCreate(trimmed, UriKind.Absolute, out var uri))
        {
            var isSsl = string.Equals(uri.Scheme, "rediss", StringComparison.OrdinalIgnoreCase);
            var port = uri.IsDefaultPort ? 6379 : uri.Port;

            var urlOptions = new ConfigurationOptions
            {
                EndPoints = { { uri.Host, port } },
                Ssl = isSsl,
                AbortOnConnectFail = false
            };

            if (!string.IsNullOrEmpty(uri.UserInfo))
            {
                var colonIndex = uri.UserInfo.IndexOf(':');
                if (colonIndex >= 0)
                {
                    var user = uri.UserInfo[..colonIndex];
                    var password = uri.UserInfo[(colonIndex + 1)..];
                    if (!string.IsNullOrEmpty(user))
                    {
                        urlOptions.User = Uri.UnescapeDataString(user);
                    }
                    if (!string.IsNullOrEmpty(password))
                    {
                        urlOptions.Password = Uri.UnescapeDataString(password);
                    }
                }
                else
                {
                    urlOptions.Password = Uri.UnescapeDataString(uri.UserInfo);
                }
            }

            var path = uri.AbsolutePath.Trim('/');
            if (int.TryParse(path, out var dbIndex) && dbIndex >= 0)
            {
                urlOptions.DefaultDatabase = dbIndex;
            }

            return urlOptions;
        }

        var options = ConfigurationOptions.Parse(trimmed);
        options.AbortOnConnectFail = false;
        return options;
    }
}
