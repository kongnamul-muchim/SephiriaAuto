using SephiriaOptimizer.Models;
using SephiriaOptimizer.Services;

namespace SephiriaOptimizer.Algorithms;

/// <summary>
/// 최적화 서비스 구현
/// </summary>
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
        OptimizationMode mode,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default
    )
    {
        return mode switch
        {
            OptimizationMode.Quick => await RunQuickOptimization(initialState, artifacts, slabs, progress, cancellationToken),
            OptimizationMode.Full => await RunFullOptimization(initialState, artifacts, slabs, progress, cancellationToken),
            _ => throw new ArgumentException($"알 수 없는 최적화 모드: {mode}")
        };
    }
    
    /// <summary>
    /// 빠른 최적화 (유전 알고리즘)
    /// </summary>
    private async Task<OptimizationResult> RunQuickOptimization(
        InventoryState initialState,
        IReadOnlyList<Artifact> artifacts,
        IReadOnlyList<Slab> slabs,
        IProgress<string>? progress,
        CancellationToken cancellationToken
    )
    {
        progress?.Report("빠른 최적화 시작 (유전 알고리즘)...");
        
        var ga = new GeneticAlgorithmOptimizer(_scoreCalculator);
        var result = await ga.RunAsync(initialState, artifacts, slabs, progress, cancellationToken);
        
        progress?.Report($"완료! 최고점: {result.BestScore:F2}, 시간: {result.ElapsedTime.TotalSeconds:F1}초");
        
        return result;
    }
    
    /// <summary>
    /// 완전 최적화 (백트래킹 + 가지치기)
    /// </summary>
    private async Task<OptimizationResult> RunFullOptimization(
        InventoryState initialState,
        IReadOnlyList<Artifact> artifacts,
        IReadOnlyList<Slab> slabs,
        IProgress<string>? progress,
        CancellationToken cancellationToken
    )
    {
        progress?.Report("완전 최적화 시작 (백트래킹 + 가지치기)...");
        
        var bt = new BacktrackingOptimizer(_scoreCalculator);
        var result = await bt.RunAsync(initialState, artifacts, slabs, progress, cancellationToken);
        
        progress?.Report($"완료! 최고점: {result.BestScore:F2}, 시간: {result.ElapsedTime.TotalSeconds:F1}초");
        
        return result;
    }
}
