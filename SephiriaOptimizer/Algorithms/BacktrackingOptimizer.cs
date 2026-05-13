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
    
    public BacktrackingOptimizer(IScoreCalculator scoreCalculator)
    {
        _scoreCalculator = scoreCalculator;
    }
    
    private void Reset()
    {
        _bestState = null;
        _bestScore = 0;
        _evaluatedCount = 0;
        _prunedCount = 0;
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
        return await Task.Run(() =>
        {
            Reset();
            var startTime = DateTime.Now;
            
            progress?.Report("완전 최적화 시작...");
            
            var artifactCombinations = GenerateArtifactCombinations(initialInventory, artifacts, initialInventory.SlotCount);
            
            progress?.Report($"아티팩트 조합 {artifactCombinations.Count} 개 생성");
            
            int totalCombinations = artifactCombinations.Count;
            int processed = 0;
            
            foreach (var artifactPlacement in artifactCombinations)
            {
                if (cancellationToken.IsCancellationRequested)
                    throw new OperationCanceledException();
                
                var inventory = new InventoryState(initialInventory.Width, initialInventory.Height);
                
                foreach (var (slotIndex, artifactId, level) in artifactPlacement)
                {
                    inventory.SetItem(slotIndex, new InventoryItem(ItemType.Artifact, artifactId, level, 0));
                }
                
                OptimizeSlabs(inventory, artifacts, slabs);
                
                processed++;
                if (processed % 50 == 0)
                {
                    progress?.Report($"{processed}/{totalCombinations} 처리 (최고점: {_bestScore:F2})");
                }
            }
            
            var elapsed = DateTime.Now - startTime;
            progress?.Report($"완료! 최고점: {_bestScore:F2}");
            
            return new OptimizationResult(
                BestState: _bestState ?? initialInventory,
                BestScore: _bestScore,
                ElapsedTime: elapsed,
                Generations: 0,
                EvaluatedCount: _evaluatedCount
            );
        }, cancellationToken);
    }
    
    /// <summary>
    /// 아티팩트 조합 생성 (현재 인벤토리의 아이템만)
    /// </summary>
    private List<List<(int slotIndex, int artifactId, int level)>> GenerateArtifactCombinations(
        InventoryState initialInventory, IReadOnlyList<Artifact> artifacts, int slotCount)
    {
        var combinations = new List<List<(int, int, int)>>();
        
        // 현재 인벤토리에서 아티팩트만 추출
        var itemsInInventory = new List<(int artifactId, int level)>();
        for (int i = 0; i < initialInventory.Slots.Length; i++)
        {
            var item = initialInventory.Slots[i];
            if (item != null && item.Type == ItemType.Artifact)
            {
                itemsInInventory.Add((item.DataId, item.BaseLevel));
            }
        }
        
        if (itemsInInventory.Count == 0)
        {
            return combinations;  // 빈 조합 반환
        }
        
        // 모든 순열 시도 (최대 500 개로 제한, 성능 고려)
        var perms = GetPermutations(itemsInInventory, Math.Min(itemsInInventory.Count, slotCount));
        foreach (var perm in perms.Take(500))
        {
            var placement = new List<(int, int, int)>();
            var availableSlots = Enumerable.Range(0, slotCount).ToList();
            
            foreach (var (artifactId, level) in perm)
            {
                if (availableSlots.Count == 0) break;
                var slot = availableSlots[0];
                availableSlots.RemoveAt(0);
                placement.Add((slot, artifactId, level));
            }
            
            combinations.Add(placement);
        }
        
        return combinations;
    }
    
    /// <summary>
    /// 순열 생성 (인덱스 기반으로 중복 아이템도 올바르게 처리)
    /// </summary>
    private IEnumerable<List<(int artifactId, int level)>> GetPermutations(List<(int, int)> items, int length)
    {
        if (length == 1)
        {
            foreach (var item in items)
            {
                yield return new List<(int, int)> { item };
            }
            yield break;
        }
        
        for (int i = 0; i < items.Count; i++)
        {
            var item = items[i];
            // 인덱스로 제거하여 값이 같은 중복 아이템도 하나만 제거됨
            var remaining = items.Where((_, idx) => idx != i).ToList();
            foreach (var perm in GetPermutations(remaining, length - 1))
            {
                perm.Insert(0, item);
                yield return perm;
            }
        }
    }
    
    /// <summary>
    /// 석판 배치 최적화 (그리디)
    /// </summary>
    private void OptimizeSlabs(InventoryState inventory, IReadOnlyList<Artifact> artifacts, IReadOnlyList<Slab> slabs)
    {
        var emptySlots = inventory.GetEmptySlotIndices().ToList();
        if (emptySlots.Count == 0)
        {
            EvaluateAndSave(inventory, artifacts, slabs);
            return;
        }
        
        // 현재 인벤토리에 있는 석판만 추출 (DB 전체가 아님)
        var slabItemsInInventory = new List<(int slotIndex, int dataId)>();
        for (int i = 0; i < inventory.Slots.Length; i++)
        {
            var item = inventory.Slots[i];
            if (item != null && item.Type == ItemType.Slab)
            {
                slabItemsInInventory.Add((i, item.DataId));
            }
        }
        
        // 이미 배치된 석판이 없으면 빈 슬롯에 하나씩 테스트 (최대 3개)
        if (slabItemsInInventory.Count == 0)
        {
            EvaluateAndSave(inventory, artifacts, slabs);
            return;
        }
        
        // 기존 석판 위치 최적화: 각 석판에 대해 최선의 위치 찾기
        foreach (var (originalSlot, slabDataId) in slabItemsInInventory)
        {
            inventory.ClearSlot(originalSlot);
        }
        
        var availableSlots = inventory.GetEmptySlotIndices().ToList();
        
        // 간단한 그리디: 각 석판을 빈 슬롯에 하나씩 배치하며 최고점 찾기
        foreach (var (originalSlot, slabDataId) in slabItemsInInventory)
        {
            int bestSlotIdx = -1;
            double bestScore = double.MinValue;
            
            foreach (var slotIdx in availableSlots)
            {
                inventory.SetItem(slotIdx, new InventoryItem(ItemType.Slab, slabDataId, 0, 0));
                var score = _scoreCalculator.Calculate(inventory, artifacts, slabs);
                
                if (score > bestScore)
                {
                    bestScore = score;
                    bestSlotIdx = slotIdx;
                }
                
                inventory.ClearSlot(slotIdx);
            }
            
            if (bestSlotIdx >= 0)
            {
                inventory.SetItem(bestSlotIdx, new InventoryItem(ItemType.Slab, slabDataId, 0, 0));
                availableSlots.Remove(bestSlotIdx);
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
