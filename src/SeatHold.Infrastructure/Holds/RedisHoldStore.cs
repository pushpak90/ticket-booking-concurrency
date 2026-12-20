using SeatHold.Application.Holds;
using StackExchange.Redis;

namespace SeatHold.Infrastructure.Holds;

/// <summary>
/// Redis-backed hold store using SET NX EX and atomic Lua compare-and-delete.
/// </summary>
internal sealed class RedisHoldStore(
    IConnectionMultiplexer redis,
    TimeProvider timeProvider) : IHoldStore
{
    private const string ReleaseLuaScript = """
        if redis.call("GET", KEYS[1]) == ARGV[1] then
          return redis.call("DEL", KEYS[1])
        else
          return 0
        end
        """;

    public static string BuildKey(Guid showId, Guid seatId) => $"hold:{showId}:{seatId}";

    public async Task<HoldAcquireResult> TryAcquireAsync(
        Guid showId,
        Guid seatId,
        string userId,
        TimeSpan ttl,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var db = redis.GetDatabase();
        var key = BuildKey(showId, seatId);

        if (await db.StringSetAsync(key, userId, ttl, When.NotExists))
        {
            return HoldAcquireResult.Acquired;
        }

        var existingOwner = await db.StringGetAsync(key);
        if (existingOwner.HasValue && string.Equals(existingOwner.ToString(), userId, StringComparison.Ordinal))
        {
            return HoldAcquireResult.AlreadyHeldByCaller;
        }

        return HoldAcquireResult.HeldByOther;
    }

    public async Task ReleaseIfOwnedAsync(
        Guid showId,
        Guid seatId,
        string userId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var db = redis.GetDatabase();
        await db.ScriptEvaluateAsync(
            ReleaseLuaScript,
            [BuildKey(showId, seatId)],
            [userId]);
    }

    public async Task<IReadOnlyDictionary<Guid, ActiveHoldInfo>> GetActiveHoldsAsync(
        Guid showId,
        IReadOnlyList<Guid> seatIds,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var result = new Dictionary<Guid, ActiveHoldInfo>();
        if (seatIds.Count == 0)
        {
            return result;
        }

        var db = redis.GetDatabase();
        var keys = seatIds.Select(id => (RedisKey)BuildKey(showId, id)).ToArray();
        var values = await db.StringGetAsync(keys);

        var heldIndices = new List<int>();
        for (var i = 0; i < seatIds.Count; i++)
        {
            if (values[i].HasValue)
            {
                heldIndices.Add(i);
            }
        }

        if (heldIndices.Count == 0)
        {
            return result;
        }

        var batch = db.CreateBatch();
        var ttlTasks = heldIndices
            .Select(idx => batch.KeyTimeToLiveAsync(keys[idx]))
            .ToArray();
        batch.Execute();
        var ttls = await Task.WhenAll(ttlTasks);

        var nowUtc = timeProvider.GetUtcNow().UtcDateTime;
        for (var j = 0; j < heldIndices.Count; j++)
        {
            var idx = heldIndices[j];
            var ttl = ttls[j];
            DateTime? expiresAt = ttl.HasValue ? nowUtc.Add(ttl.Value) : null;
            result[seatIds[idx]] = new ActiveHoldInfo(values[idx].ToString(), expiresAt);
        }

        return result;
    }
}
