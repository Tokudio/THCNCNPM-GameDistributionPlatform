using GameDistributionPlatform.Application.Ai;

namespace GameDistributionPlatform.Infrastructure.Ai;

public sealed class AiKnowledgeCacheInvalidator : IAiKnowledgeCacheInvalidator
{
    private long _version = 1;

    public long CurrentVersion => Volatile.Read(ref _version);

    public void Invalidate() => Interlocked.Increment(ref _version);
}

