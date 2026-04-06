using SephiriaOptimizer.Models;
using SephiriaOptimizer.Services;

namespace SephiriaOptimizer.Algorithms;

/// <summary>
/// 최적화 모드
/// </summary>
public enum OptimizationMode
{
    Quick,      // 빠른 최적화 (약 1 분)
    Full        // 완전 최적화 (시간 무제한)
}

/// <summary>
/// 최적화 결과
/// </summary>
public record OptimizationResult(
    InventoryState BestState,     // 최적 상태
    double BestScore,             // 최고 점수
    TimeSpan ElapsedTime,         // 소요 시간
    int Generations,              // 세대 수 (유전 알고리즘)
    int EvaluatedCount            // 평가한 경우의 수
);

/// <summary>
/// 최적화 서비스 인터페이스
/// </summary>
public interface IOptimizerService
{
    /// <summary>
    /// 최적화를 실행합니다
    /// </summary>
    Task<OptimizationResult> OptimizeAsync(
        InventoryState initialState,
        IReadOnlyList<Artifact> artifacts,
        IReadOnlyList<Slab> slabs,
        OptimizationMode mode,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default
    );
}
