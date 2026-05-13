using SephiriaOptimizer.Models;
using SephiriaOptimizer.Services;
using SephiriaOptimizer.Algorithms;

namespace SephiriaOptimizer.Tests.Algorithms;

/// <summary>
/// OptimizerService 테스트
/// </summary>
public class OptimizerServiceTests
{
    private readonly IScoreCalculator _calculator;
    private readonly OptimizerService _service;
    private readonly List<Artifact> _artifacts;
    private readonly List<Slab> _slabs;

    public OptimizerServiceTests()
    {
        _calculator = new InventoryScoreCalculator();
        _service = new OptimizerService(_calculator);

        _artifacts = Enumerable.Range(0, 6).Select(i =>
            new Artifact(i, $"아티팩트{i}", 5, i < 2, null)
        ).ToList();

        _slabs = new List<Slab>
        {
            new("Dry", "건조", new List<SlabEffect> { new(-1, 0, 1, false), new(1, 0, 1, false) }, false, new List<ActivationCondition>()),
            new("Favor", "선의", new List<SlabEffect> { new(0, -1, 2, false) }, false, new List<ActivationCondition>())
        };
    }

    [Fact]
    public async Task OptimizeAsync_QuickMode_ReturnsResult()
    {
        // Arrange
        var initialState = new InventoryState(6, 4);
        initialState.SetItem(0, new InventoryItem(ItemType.Artifact, 0, 3, 0));
        initialState.SetItem(1, new InventoryItem(ItemType.Artifact, 1, 2, 0));
        initialState.SetItem(2, new InventoryItem(ItemType.Slab, 0, 0, 0));

        // Act
        var result = await _service.OptimizeAsync(
            initialState, _artifacts, _slabs,
            new List<int>(),
            OptimizationMode.Quick,
            progress: null,
            CancellationToken.None
        );

        // Assert
        Assert.NotNull(result);
        Assert.NotNull(result.BestState);
        Assert.True(result.BestScore >= 0);
        Assert.True(result.Generations > 0);
    }

    [Fact]
    public async Task OptimizeAsync_FullMode_ReturnsResult()
    {
        // Arrange
        var initialState = new InventoryState(6, 4);
        initialState.SetItem(0, new InventoryItem(ItemType.Artifact, 0, 3, 0));
        initialState.SetItem(1, new InventoryItem(ItemType.Artifact, 1, 2, 0));

        // Act
        var result = await _service.OptimizeAsync(
            initialState, _artifacts, _slabs,
            new List<int>(),
            OptimizationMode.Full,
            progress: null,
            CancellationToken.None
        );

        // Assert
        Assert.NotNull(result);
        Assert.NotNull(result.BestState);
        Assert.True(result.BestScore >= 0);
        Assert.True(result.EvaluatedCount >= 0);
    }

    [Fact]
    public async Task OptimizeAsync_WithPriorityArtifacts_Works()
    {
        // Arrange
        var initialState = new InventoryState(6, 4);
        initialState.SetItem(0, new InventoryItem(ItemType.Artifact, 0, 3, 0));
        initialState.SetItem(1, new InventoryItem(ItemType.Artifact, 1, 2, 0));
        initialState.SetItem(2, new InventoryItem(ItemType.Slab, 0, 0, 0));

        var priorityIds = new List<int> { 0 };  // 아티팩트0 우선 강화

        // Act
        var result = await _service.OptimizeAsync(
            initialState, _artifacts, _slabs, priorityIds,
            OptimizationMode.Quick,
            progress: null,
            CancellationToken.None
        );

        // Assert
        Assert.NotNull(result);
        Assert.True(result.BestScore >= 0);
    }

    [Fact]
    public async Task OptimizeAsync_FullMode_WithProgress_ReportsMessages()
    {
        // Arrange
        var initialState = new InventoryState(6, 4);
        initialState.SetItem(0, new InventoryItem(ItemType.Artifact, 0, 3, 0));

        var messages = new List<string>();
        var progress = new Progress<string>(msg => messages.Add(msg));

        // Act
        var result = await _service.OptimizeAsync(
            initialState, _artifacts, _slabs,
            new List<int>(),
            OptimizationMode.Full,
            progress: progress,
            CancellationToken.None
        );

        // Assert
        Assert.NotEmpty(messages);
        Assert.NotNull(result);
        Assert.True(result.BestScore >= 0);
    }

    [Fact]
    public async Task OptimizeAsync_InvalidMode_ThrowsException()
    {
        // Arrange
        var initialState = new InventoryState(6, 4);
        var invalidMode = (OptimizationMode)999;

        // Act & Assert
        await Assert.ThrowsAnyAsync<ArgumentException>(async () =>
        {
            await _service.OptimizeAsync(
                initialState, _artifacts, _slabs,
                new List<int>(),
                invalidMode,
                progress: null,
                CancellationToken.None
            );
        });
    }
}
