using System.Diagnostics;
using SephiriaOptimizer.Models;
using SephiriaOptimizer.Services;
using SephiriaOptimizer.Algorithms;
using SephiriaOptimizer.Utils;

namespace SephiriaOptimizer.Tests.Performance;

/// <summary>
/// 성능 테스트
/// </summary>
public class PerformanceTests
{
    [Fact]
    public void ScoreCalculator_Performance_Test()
    {
        // Arrange
        var calculator = new InventoryScoreCalculator();
        var artifacts = Enumerable.Range(0, 50).Select(i => 
            new Artifact(i, $"아티팩트{i}", 5, false, null)
        ).ToList();
        
        var slabs = Enumerable.Range(0, 10).Select(i =>
            new Slab($"Slab{i}", $"석판{i}", new List<SlabEffect>(), false, new List<ActivationCondition>())
        ).ToList();
        
        var inventory = new InventoryState(6, 4);
        for (int i = 0; i < 12; i++)
        {
            inventory.SetItem(i, new InventoryItem(ItemType.Artifact, i % 50, 3, 0));
        }
        
        // Act - 성능 측정
        var sw = Stopwatch.StartNew();
        for (int i = 0; i < 1000; i++)
        {
            calculator.Calculate(inventory, artifacts, slabs);
        }
        sw.Stop();
        
        // Assert - 1000 회 계산이 1 초 이내
        Assert.True(sw.ElapsedMilliseconds < 1000, $"1000 회 계산에 {sw.ElapsedMilliseconds}ms 소요");
        
        Debug.WriteLine($"ScoreCalculator: 1000 회 계산 = {sw.ElapsedMilliseconds}ms");
    }
    
    [Fact]
    public async Task GeneticAlgorithm_Performance_Test()
    {
        // Arrange
        var calculator = new InventoryScoreCalculator();
        var ga = new GeneticAlgorithmOptimizer(calculator);
        
        var artifacts = Enumerable.Range(0, 20).Select(i => 
            new Artifact(i, $"아티팩트{i}", 5, i < 5, null)
        ).ToList();
        
        var slabs = Enumerable.Range(0, 5).Select(i =>
            new Slab($"Slab{i}", $"석판{i}", new List<SlabEffect>(), false, new List<ActivationCondition>())
        ).ToList();
        
        var inventory = new InventoryState(6, 4);
        
        // Act
        var sw = Stopwatch.StartNew();
        var result = await ga.RunAsync(
            inventory, artifacts, slabs,
            new List<int>(),
            progress: null,
            CancellationToken.None
        );
        sw.Stop();
        
        // Assert - 1 분 이내 완료
        Assert.True(sw.ElapsedMilliseconds < 60000, $"최적화에 {sw.ElapsedMilliseconds}ms 소요");
        
        Debug.WriteLine($"GeneticAlgorithm: {result.Generations} 세대, {sw.ElapsedMilliseconds}ms");
    }
    
    [Fact]
    public void InventoryState_Cloning_Performance_Test()
    {
        // Arrange
        var inventory = new InventoryState(6, 4);
        for (int i = 0; i < 12; i++)
        {
            inventory.SetItem(i, new InventoryItem(ItemType.Artifact, i, 3, 0));
        }
        
        // Act - 성능 측정
        var sw = Stopwatch.StartNew();
        for (int i = 0; i < 10000; i++)
        {
            var clone = inventory.Clone();
        }
        sw.Stop();
        
        // Assert - 10000 회 복사가 500ms 이내
        Assert.True(sw.ElapsedMilliseconds < 500, $"10000 회 복사에 {sw.ElapsedMilliseconds}ms 소요");
        
        Debug.WriteLine($"InventoryState.Clone: 10000 회 = {sw.ElapsedMilliseconds}ms");
    }
    
    [Fact]
    public void SlotMath_Performance_Test()
    {
        // Arrange
        var width = 6;
        var height = 4;
        
        // Act - 성능 측정
        var sw = Stopwatch.StartNew();
        for (int i = 0; i < 100000; i++)
        {
            var index = SlotMath.ToIndex(i % width, i / width, width);
            var coord = SlotMath.ToCoord(index, width);
        }
        sw.Stop();
        
        // Assert - 100000 회 계산이 100ms 이내
        Assert.True(sw.ElapsedMilliseconds < 100, $"100000 회 계산에 {sw.ElapsedMilliseconds}ms 소요");
        
        Debug.WriteLine($"SlotMath: 100000 회 = {sw.ElapsedMilliseconds}ms");
    }
}
