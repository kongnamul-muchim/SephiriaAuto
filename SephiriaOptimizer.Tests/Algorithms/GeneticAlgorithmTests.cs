using SephiriaOptimizer.Models;
using SephiriaOptimizer.Services;
using SephiriaOptimizer.Algorithms;

namespace SephiriaOptimizer.Tests.Algorithms;

/// <summary>
/// 유전 알고리즘 최적화 테스트
/// </summary>
public class GeneticAlgorithmTests
{
    private readonly IScoreCalculator _calculator;
    private readonly List<Artifact> _artifacts;
    private readonly List<Slab> _slabs;
    
    public GeneticAlgorithmTests()
    {
        _calculator = new InventoryScoreCalculator();
        
        // 테스트용 아티팩트 (10 개)
        _artifacts = Enumerable.Range(0, 10).Select(i => 
            new Artifact(i, $"아티팩트{i}", 5, i < 3, null)  // 3 개는 고유
        ).ToList();
        
        // 테스트용 석판 (5 개)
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
        var optimizer = new GeneticAlgorithmOptimizer(_calculator);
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
        Assert.True(result.ElapsedTime.TotalSeconds < 60);  // 1 분 이내
        Assert.True(result.Generations > 0);
    }
    
    [Fact]
    public async Task RunAsync_ImprovesOverGenerations()
    {
        // Arrange
        var optimizer = new GeneticAlgorithmOptimizer(_calculator);
        var initialState = new InventoryState(6, 4);
        // 초기 인벤토리에 아티팩트와 석판 추가 (최적화할 대상 필요)
        initialState.SetItem(0, new InventoryItem(ItemType.Artifact, 0, 3, 0));
        initialState.SetItem(1, new InventoryItem(ItemType.Artifact, 1, 2, 0));
        initialState.SetItem(2, new InventoryItem(ItemType.Slab, 0, 0, 0));
        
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
        // 초기 점수보다 개선되어야 함
        Assert.True(result.BestScore > 0);
    }
    
    [Fact]
    public async Task RunAsync_RespectsUniqueConstraint()
    {
        // Arrange
        var optimizer = new GeneticAlgorithmOptimizer(_calculator);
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
        // 고유 아티팩트 중복 없어야 함
        Assert.False(result.BestState.HasDuplicateUniqueArtifacts(_artifacts));
    }
}
