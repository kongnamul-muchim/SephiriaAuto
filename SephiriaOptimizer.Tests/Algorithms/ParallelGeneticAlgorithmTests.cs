using SephiriaOptimizer.Models;
using SephiriaOptimizer.Services;
using SephiriaOptimizer.Algorithms;

namespace SephiriaOptimizer.Tests.Algorithms;

/// <summary>
/// 병렬 유전 알고리즘 테스트
/// </summary>
public class ParallelGeneticAlgorithmTests
{
    private readonly IScoreCalculator _calculator;
    private readonly List<Artifact> _artifacts;
    private readonly List<Slab> _slabs;
    
    public ParallelGeneticAlgorithmTests()
    {
        _calculator = new InventoryScoreCalculator();
        
        _artifacts = Enumerable.Range(0, 10).Select(i => 
            new Artifact(i, $"아티팩트{i}", 5, i < 3, null)
        ).ToList();
        
        _slabs = new List<Slab>
        {
            new("Dry", "건조", new List<SlabEffect> { new(-1, 0, 1, false), new(1, 0, 1, false) }, false, new List<ActivationCondition>()),
            new("Favor", "선의", new List<SlabEffect> { new(0, -1, 2, false) }, false, new List<ActivationCondition>())
        };
    }
    
    [Fact]
    public async Task RunAsync_ProducesValidResult()
    {
        // Arrange
        var optimizer = new ParallelGeneticAlgorithmOptimizer(_calculator);
        var initialState = new InventoryState(6, 4);
        
        // Act
        var result = await optimizer.RunAsync(
            initialState,
            _artifacts,
            _slabs,
            new List<int>(),
            progress: null,
            CancellationToken.None
        );
        
        // Assert
        Assert.NotNull(result);
        Assert.NotNull(result.BestState);
        Assert.True(result.BestScore >= 0);
        Assert.True(result.ElapsedTime.TotalSeconds < 120);  // 2 분 이내
    }
    
    [Fact]
    public async Task RunAsync_RespectsUniqueConstraint()
    {
        // Arrange
        var optimizer = new ParallelGeneticAlgorithmOptimizer(_calculator);
        var initialState = new InventoryState(6, 4);
        
        // Act
        var result = await optimizer.RunAsync(
            initialState,
            _artifacts,
            _slabs,
            new List<int>(),
            progress: null,
            CancellationToken.None
        );
        
        // Assert
        Assert.False(result.BestState.HasDuplicateUniqueArtifacts(_artifacts));
    }
}
