using System.Collections.Concurrent;
using SephiriaOptimizer.Models;

namespace SephiriaOptimizer.Services;

/// <summary>
/// 점수 계산 결과를 캐싱하는 데코레이터
/// 동일한 인벤토리 상태에 대한 중복 계산을 방지하여 성능 향상
/// 
/// 캐시 전략:
/// - 각 EvaluatePopulationAsync 호출마다 새 캐시 인스턴스 사용 (intra-generation)
/// - ConcurrentDictionary로 병렬 환경에서도 안전
/// - InventoryState의 해시 코드 기반 (빠른 조회)
/// </summary>
public class CachedScoreCalculator : IScoreCalculator
{
    private readonly IScoreCalculator _inner;
    private readonly ConcurrentDictionary<int, double> _cache = new();
    private int _hitCount;
    private int _missCount;

    public CachedScoreCalculator(IScoreCalculator inner)
    {
        _inner = inner;
    }

    public double Calculate(InventoryState inventory, IReadOnlyList<Artifact> artifacts, IReadOnlyList<Slab> slabs)
    {
        var hash = ComputeStateHash(inventory);
        
        if (_cache.TryGetValue(hash, out var cached))
        {
            Interlocked.Increment(ref _hitCount);
            return cached;
        }

        Interlocked.Increment(ref _missCount);
        var score = _inner.Calculate(inventory, artifacts, slabs);
        _cache.TryAdd(hash, score);
        return score;
    }

    public ScoreBreakdown CalculateWithBreakdown(InventoryState inventory, IReadOnlyList<Artifact> artifacts, IReadOnlyList<Slab> slabs)
    {
        // 캐시 우회: 상세 점수가 필요하면 직접 계산 (정확성 우선)
        return _inner.CalculateWithBreakdown(inventory, artifacts, slabs);
    }

    /// <summary>
    /// 세대 전환 시 캐시 초기화 (이전 세대 점수는 무효)
    /// </summary>
    public void ResetCache()
    {
        _cache.Clear();
    }

    /// <summary>
    /// 캐시 히트율 통계 (디버깅용)
    /// </summary>
    public (int hits, int misses, double hitRate) GetStats()
    {
        int total = _hitCount + _missCount;
        double rate = total > 0 ? (double)_hitCount / total * 100 : 0;
        return (_hitCount, _missCount, rate);
    }

    /// <summary>
    /// InventoryState의 빠른 해시 계산
    /// 충돌 가능성은 있으나 캐시이므로 정확성에 영향 없음
    /// </summary>
    private static int ComputeStateHash(InventoryState state)
    {
        var hash = new HashCode();
        hash.Add(state.Width);
        hash.Add(state.Height);

        foreach (var slot in state.Slots)
        {
            if (slot == null || slot.IsEmpty)
            {
                hash.Add(0);
            }
            else
            {
                hash.Add((int)slot.Type);
                hash.Add(slot.DataId);
                hash.Add(slot.BaseLevel);
                hash.Add(slot.Rotation);
                hash.Add(slot.IsFixed);
            }
        }

        return hash.ToHashCode();
    }
}
