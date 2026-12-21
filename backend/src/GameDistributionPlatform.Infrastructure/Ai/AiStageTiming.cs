using System.Diagnostics;
using Microsoft.Extensions.Logging;

namespace GameDistributionPlatform.Infrastructure.Ai;

internal sealed class AiStageTiming(ILogger? logger, string stage) : IDisposable
{
    private readonly Stopwatch elapsed = Stopwatch.StartNew();

    public void Dispose() => logger?.LogInformation(
        "AI stage {Stage} elapsed {ElapsedMs} ms trace {TraceId}",
        stage, elapsed.ElapsedMilliseconds, Activity.Current?.TraceId.ToString());
}
