using SephiriaOptimizer.Models;
using SephiriaOptimizer.Services;

namespace SephiriaOptimizer.Algorithms;

public class OptimizerService : IOptimizerService
{
    private readonly IScoreCalculator _scoreCalculator;
    
    public OptimizerService(IScoreCalculator scoreCalculator)
    {
        _scoreCalculator = scoreCalculator;
    }
    
    public async Task<OptimizationResult> OptimizeAsync(
        InventoryState initialState,
        IReadOnlyList<Artifact> artifacts,
        IReadOnlyList<Slab> slabs,
        List<int> priorityArtifactIds,
        OptimizationMode mode,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default
    )
    {
        return mode switch
        {
            OptimizationMode.Quick => await RunQuickOptimization(initialState, artifacts, slabs, priorityArtifactIds, progress, cancellationToken),
            OptimizationMode.Full => await RunFullOptimization(initialState, artifacts, slabs, priorityArtifactIds, progress, cancellationToken),
            _ => throw new ArgumentException($"알 수 없는 최적화 모드: {mode}")
        };
    }
    
    private async Task<OptimizationResult> RunQuickOptimization(
        InventoryState initialState,
        IReadOnlyList<Artifact> artifacts,
        IReadOnlyList<Slab> slabs,
        List<int> priorityArtifactIds,
        IProgress<string>? progress,
        CancellationToken cancellationToken
    )
    {
        progress?.Report("빠른 최적화 시작 (유전 알고리즘)...");
        progress?.Report($"우선강화: {priorityArtifactIds.Count}개 아이템");
        
        var ga = new GeneticAlgorithmOptimizer(_scoreCalculator);
        var result = await ga.RunAsync(initialState, artifacts, slabs, priorityArtifactIds, progress, cancellationToken);
        
        progress?.Report($"완료! 최고점: {result.BestScore:F2}, 시간: {result.ElapsedTime.TotalSeconds:F1}초");
        
        return result;
    }
    
    private async Task<OptimizationResult> RunFullOptimization(
        InventoryState initialState,
        IReadOnlyList<Artifact> artifacts,
        IReadOnlyList<Slab> slabs,
        List<int> priorityArtifactIds,
        IProgress<string>? progress,
        CancellationToken cancellationToken
    )
    {
        progress?.Report("완전 최적화 시작 (백트래킹)...");
        progress?.Report($"우선강화: {priorityArtifactIds.Count}개 아이템");
        
        var bt = new BacktrackingOptimizer(_scoreCalculator);
        var result = await bt.RunAsync(initialState, artifacts, slabs, progress, cancellationToken);
        
        progress?.Report($"완료! 최고점: {result.BestScore:F2}, 시간: {result.ElapsedTime.TotalSeconds:F1}초");
        
        return result;
    }
}
