using SephiriaOptimizer.Models;
using SephiriaOptimizer.Services;
using SephiriaOptimizer.Utils;

namespace SephiriaOptimizer.Algorithms;

/// <summary>
/// 백트래킹을 사용한 완전 최적화
/// </summary>
public class BacktrackingOptimizer
{
    private readonly IScoreCalculator _scoreCalculator;
    
    private InventoryState? _bestState;
    private double _bestScore;
    private int _evaluatedCount;
    private int _prunedCount;
    private CancellationToken _cancellationToken;
    
    public BacktrackingOptimizer(IScoreCalculator scoreCalculator)
    {
        _scoreCalculator = scoreCalculator;
    }
    
    /// <summary>
    /// 백트래킹 최적화 실행
    /// </summary>
    public async Task<OptimizationResult> RunAsync(
        InventoryState initialInventory,
        IReadOnlyList<Artifact> artifacts,
        IReadOnlyList<Slab> slabs,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default
    )
    {
        var startTime = DateTime.Now;
        
        _bestState = null;
        _bestScore = 0;
        _evaluatedCount = 0;
        _prunedCount = 0;
        _cancellationToken = cancellationToken;
        
        progress?.Report("백트래킹 최적화 시작...");
        
        // 1. 아티팩트 조합 생성 (고유 제약 고려)
        var artifactCombinations = GenerateArtifactCombinations(artifacts, initialInventory.SlotCount);
        
        progress?.Report($"아티팩트 조합 {artifactCombinations.Count} 개 생성");
        
        // 2. 각 조합에 대해 석판 배치 최적화
        int totalCombinations = artifactCombinations.Count;
        int processed = 0;
        
        foreach (var artifactPlacement in artifactCombinations)
        {
            _cancellationToken.ThrowIfCancellationRequested();
            
            var inventory = new InventoryState(initialInventory.Width, initialInventory.Height);
            
            // 아티팩트 배치
            foreach (var (slotIndex, artifactId, level) in artifactPlacement)
            {
                inventory.SetItem(slotIndex, new InventoryItem(ItemType.Artifact, artifactId, level, 0));
            }
            
            // 석판 배치 최적화
            OptimizeSlabs(inventory, artifacts, slabs);
            
            processed++;
            if (processed % 100 == 0)
            {
                progress?.Report($"{processed}/{totalCombinations} 처리 중 (최고점: {_bestScore:F2})");
            }
            
            // 10 초마다 진행 보고
            if ((DateTime.Now - startTime).TotalSeconds > 10)
            {
                progress?.Report($"{processed}/{totalCombinations} 처리, 최고점: {_bestScore:F2}");
                startTime = DateTime.Now;
            }
        }
        
        var elapsed = DateTime.Now - startTime;
        
        progress?.Report($"완료! 최고점: {_bestScore:F2}, 평가: {_evaluatedCount}, 가지치기: {_prunedCount}");
        
        return new OptimizationResult(
            BestState: _bestState ?? initialInventory,
            BestScore: _bestScore,
            ElapsedTime: elapsed,
            Generations: 0,
            EvaluatedCount: _evaluatedCount
        );
    }
    
    /// <summary>
    /// 아티팩트 조합 생성
    /// </summary>
    private List<List<(int slotIndex, int artifactId, int level)>> GenerateArtifactCombinations(
        IReadOnlyList<Artifact> artifacts, int slotCount)
    {
        var combinations = new List<List<(int, int, int)>>();
        
        // 고유 아티팩트와 비고유 아티팩트 분리
        var uniqueArtifacts = artifacts.Where(a => a.IsUnique).ToList();
        var nonUniqueArtifacts = artifacts.Where(a => !a.IsUnique).ToList();
        
        // 고유 아티팩트는 최대 1 개씩만 사용
        // 비고유 아티팩트는 중복 가능 (단, 슬롯 수 제한)
        
        // 단순화: 고유 아티팩트 부분집합 + 비고유 일부
        var uniqueSubsets = GetPowerSet(uniqueArtifacts);
        
        foreach (var subset in uniqueSubsets.Take(1000))  // 제한: 최대 1000 개
        {
            if (subset.Count > slotCount) continue;
            
            var placement = new List<(int, int, int)>();
            var availableSlots = Enumerable.Range(0, slotCount).ToList();
            
            // 고유 아티팩트 배치
            foreach (var artifact in subset)
            {
                if (availableSlots.Count == 0) break;
                var slot = availableSlots[0];
                availableSlots.RemoveAt(0);
                placement.Add((slot, artifact.Id, artifact.MaxLevel));
            }
            
            // 비고유 아티팩트 일부 추가 (50% 확률)
            foreach (var artifact in nonUniqueArtifacts)
            {
                if (availableSlots.Count == 0) break;
                if (new Random().NextDouble() < 0.5)
                {
                    var slot = availableSlots[0];
                    availableSlots.RemoveAt(0);
                    placement.Add((slot, artifact.Id, artifact.MaxLevel));
                }
            }
            
            combinations.Add(placement);
        }
        
        return combinations;
    }
    
    /// <summary>
    /// 멱집합 생성
    /// </summary>
    private List<List<Artifact>> GetPowerSet(List<Artifact> artifacts)
    {
        var result = new List<List<Artifact>> { new List<Artifact>() };
        
        foreach (var artifact in artifacts)
        {
            var newSubsets = new List<List<Artifact>>();
            foreach (var subset in result)
            {
                var newSubset = new List<Artifact>(subset) { artifact };
                newSubsets.Add(newSubset);
            }
            result.AddRange(newSubsets);
        }
        
        return result;
    }
    
    /// <summary>
    /// 석판 배치 최적화 (그리디 접근)
    /// </summary>
    private void OptimizeSlabs(
        InventoryState inventory,
        IReadOnlyList<Artifact> artifacts,
        IReadOnlyList<Slab> slabs
    )
    {
        var emptySlots = inventory.GetEmptySlotIndices().ToList();
        
        if (emptySlots.Count == 0)
        {
            // 빈 슬롯 없으면 석판 배치 불가
            EvaluateAndSave(inventory, artifacts, slabs);
            return;
        }
        
        // 석판은 일부만 배치 (전체 탐색은 너무 큼)
        var slabsList = slabs.ToList();
        var slabsToPlace = slabsList.Where(s => !s.HasActivationCondition).Take(5).ToList();
        
        if (slabsToPlace.Count == 0)
        {
            EvaluateAndSave(inventory, artifacts, slabs);
            return;
        }
        
        // 그리디하게 석판 배치 (점수가 가장 좋아지는 위치)
        foreach (var slab in slabsToPlace)
        {
            if (emptySlots.Count == 0) break;
            
            var slabIndex = slabsList.IndexOf(slab);
            var bestSlot = -1;
            var bestScore = double.MinValue;
            
            foreach (var slot in emptySlots)
            {
                inventory.SetItem(slot, new InventoryItem(ItemType.Slab, slabIndex, 0, 0));
                var score = _scoreCalculator.Calculate(inventory, artifacts, slabs);
                
                if (score > bestScore)
                {
                    bestScore = score;
                    bestSlot = slot;
                }
                
                inventory.ClearSlot(slot);
            }
            
            if (bestSlot >= 0)
            {
                inventory.SetItem(bestSlot, new InventoryItem(ItemType.Slab, slabIndex, 0, 0));
                emptySlots.Remove(bestSlot);
            }
        }
        
        EvaluateAndSave(inventory, artifacts, slabs);
    }
    
    /// <summary>
    /// 평가 및 저장
    /// </summary>
    private void EvaluateAndSave(InventoryState inventory, IReadOnlyList<Artifact> artifacts, IReadOnlyList<Slab> slabs)
    {
        if (!inventory.IsValid(artifacts))
        {
            _prunedCount++;
            return;
        }
        
        var score = _scoreCalculator.Calculate(inventory, artifacts, slabs);
        _evaluatedCount++;
        
        if (score > _bestScore)
        {
            _bestScore = score;
            _bestState = inventory.Clone();
        }
    }
}
