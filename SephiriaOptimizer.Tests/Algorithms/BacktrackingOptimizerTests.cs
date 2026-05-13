using SephiriaOptimizer.Models;
using SephiriaOptimizer.Services;
using SephiriaOptimizer.Algorithms;

namespace SephiriaOptimizer.Tests.Algorithms;

/// <summary>
/// 백트래킹 최적화 테스트
/// </summary>
public class BacktrackingOptimizerTests
{
    private readonly IScoreCalculator _calculator;
    private readonly List<Artifact> _artifacts;
    private readonly List<Slab> _slabs;

    public BacktrackingOptimizerTests()
    {
        _calculator = new InventoryScoreCalculator();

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
    public async Task RunAsync_EmptyInventory_ReturnsZeroScore()
    {
        // Arrange
        var optimizer = new BacktrackingOptimizer(_calculator);
        var initialState = new InventoryState(6, 4);

        // Act
        var result = await optimizer.RunAsync(
            initialState, _artifacts, _slabs,
            progress: null, CancellationToken.None
        );

        // Assert
        Assert.NotNull(result);
        Assert.NotNull(result.BestState);
        Assert.Equal(0, result.BestScore);
        Assert.True(result.ElapsedTime.TotalSeconds >= 0);
    }

    [Fact]
    public async Task RunAsync_WithArtifacts_ProducesValidResult()
    {
        // Arrange
        var optimizer = new BacktrackingOptimizer(_calculator);
        var initialState = new InventoryState(6, 4);
        initialState.SetItem(0, new InventoryItem(ItemType.Artifact, 0, 3, 0));
        initialState.SetItem(1, new InventoryItem(ItemType.Artifact, 1, 2, 0));
        initialState.SetItem(2, new InventoryItem(ItemType.Artifact, 2, 4, 0));

        // Act
        var result = await optimizer.RunAsync(
            initialState, _artifacts, _slabs,
            progress: null, CancellationToken.None
        );

        // Assert
        Assert.NotNull(result);
        Assert.NotNull(result.BestState);
        Assert.True(result.BestScore >= 0);
        Assert.True(result.EvaluatedCount >= 0);
    }

    [Fact]
    public async Task RunAsync_WithSlabs_UsesGreedyPlacement()
    {
        // Arrange
        var optimizer = new BacktrackingOptimizer(_calculator);
        var initialState = new InventoryState(6, 4);
        initialState.SetItem(0, new InventoryItem(ItemType.Artifact, 0, 3, 0));
        initialState.SetItem(1, new InventoryItem(ItemType.Slab, 0, 0, 0));  // Dry slab

        // Act
        var result = await optimizer.RunAsync(
            initialState, _artifacts, _slabs,
            progress: null, CancellationToken.None
        );

        // Assert
        Assert.NotNull(result);
        Assert.NotNull(result.BestState);
        // 석판이 활성화되면 점수에 반영되어야 함
        Assert.True(result.BestScore >= 0);
    }

    [Fact]
    public async Task RunAsync_RespectsCancellation()
    {
        // Arrange
        var optimizer = new BacktrackingOptimizer(_calculator);
        var initialState = new InventoryState(6, 4);
        initialState.SetItem(0, new InventoryItem(ItemType.Artifact, 0, 3, 0));
        initialState.SetItem(1, new InventoryItem(ItemType.Artifact, 1, 2, 0));
        initialState.SetItem(2, new InventoryItem(ItemType.Artifact, 2, 4, 0));
        initialState.SetItem(3, new InventoryItem(ItemType.Artifact, 3, 1, 0));

        var cts = new CancellationTokenSource();
        cts.Cancel();  // 시작 전에 이미 취소

        // Act & Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await optimizer.RunAsync(
                initialState, _artifacts, _slabs,
                progress: null, cts.Token
            );
        });
    }

    [Fact]
    public async Task RunAsync_ReportsProgress()
    {
        // Arrange
        var optimizer = new BacktrackingOptimizer(_calculator);
        var initialState = new InventoryState(6, 4);
        initialState.SetItem(0, new InventoryItem(ItemType.Artifact, 0, 3, 0));
        initialState.SetItem(1, new InventoryItem(ItemType.Artifact, 1, 2, 0));

        var progressMessages = new List<string>();
        var progress = new Progress<string>(msg => progressMessages.Add(msg));

        // Act
        var result = await optimizer.RunAsync(
            initialState, _artifacts, _slabs,
            progress: progress, CancellationToken.None
        );

        // Assert
        Assert.NotEmpty(progressMessages);
        Assert.Contains(progressMessages, msg => msg.Contains("완료"));
    }
}
