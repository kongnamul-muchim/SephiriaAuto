using SephiriaOptimizer.Models;

namespace SephiriaOptimizer.Algorithms;

public enum OptimizationMode
{
    Quick,
    Full
}

public record OptimizationResult(
    InventoryState BestState,
    double BestScore,
    TimeSpan ElapsedTime,
    int Generations,
    int EvaluatedCount
);

public interface IOptimizerService
{
    Task<OptimizationResult> OptimizeAsync(
        InventoryState initialState,
        IReadOnlyList<Artifact> artifacts,
        IReadOnlyList<Slab> slabs,
        List<int> priorityArtifactIds,
        OptimizationMode mode,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default
    );
}
