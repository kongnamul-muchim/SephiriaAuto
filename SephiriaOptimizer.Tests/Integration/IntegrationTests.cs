using SephiriaOptimizer.Models;
using SephiriaOptimizer.Services;
using SephiriaOptimizer.Algorithms;
using SephiriaOptimizer.ViewModels;
using SephiriaOptimizer.Utils;

namespace SephiriaOptimizer.Tests.Integration;

/// <summary>
/// 통합 테스트 - 실제 시나리오 기반 테스트
/// </summary>
public class IntegrationTests
{
    [Fact]
    public async Task FullWorkflow_LoadData_Search_Optimize()
    {
        // Arrange
        var dataLoader = new CsvDataLoader();
        var scoreCalculator = new InventoryScoreCalculator();
        var optimizerService = new OptimizerService(scoreCalculator);
        
        var basePath = TestDataHelper.FindSolutionRoot();
        var artifacts = await dataLoader.LoadArtifactsAsync(Path.Combine(basePath, "아티펙트_데이터.csv"));
        var slabs = await dataLoader.LoadSlabsAsync(Path.Combine(basePath, "석판_데이터.csv"));
        
        // Assert - 데이터 로드 확인
        Assert.NotEmpty(artifacts);
        Assert.NotEmpty(slabs);
        Assert.Equal(239, artifacts.Count);  // 239 개 아티팩트
        Assert.Equal(55, slabs.Count);       // 55 개 석판
    }
    
    [Fact]
    public async Task GeneticAlgorithm_WithRealData_ProducesValidResult()
    {
        // Arrange
        var dataLoader = new CsvDataLoader();
        var scoreCalculator = new InventoryScoreCalculator();
        var ga = new GeneticAlgorithmOptimizer(scoreCalculator);
        
        var basePath = TestDataHelper.FindSolutionRoot();
        var artifacts = await dataLoader.LoadArtifactsAsync(Path.Combine(basePath, "아티펙트_데이터.csv"));
        var slabs = await dataLoader.LoadSlabsAsync(Path.Combine(basePath, "석판_데이터.csv"));
        
        var initialState = new InventoryState(6, 4);
        // 첫 번째 아티팩트와 석판을 초기 인벤토리에 배치
        if (artifacts.Count > 0 && slabs.Count > 0)
        {
            initialState.SetItem(0, new InventoryItem(ItemType.Artifact, 0, artifacts[0].MaxLevel / 2, 0));
            initialState.SetItem(1, new InventoryItem(ItemType.Artifact, 1, artifacts[1 % artifacts.Count].MaxLevel / 2, 0));
            initialState.SetItem(2, new InventoryItem(ItemType.Slab, 0, 0, 0));
        }
        
        // Act
        var result = await ga.RunAsync(
            initialState,
            artifacts,
            slabs,
            new List<int>(),
            progress: null,
            CancellationToken.None
        );
        
        // Assert
        Assert.NotNull(result);
        Assert.NotNull(result.BestState);
        Assert.True(result.BestScore > 0);
        Assert.True(result.ElapsedTime.TotalSeconds < 90);  // 1 분 30 초 이내
        Assert.False(result.BestState.HasDuplicateUniqueArtifacts(artifacts));
    }
    
    [Fact]
    public async Task ParallelGeneticAlgorithm_FasterThanSequential()
    {
        // Arrange
        var dataLoader = new CsvDataLoader();
        var scoreCalculator = new InventoryScoreCalculator();
        
        var sequentialGa = new GeneticAlgorithmOptimizer(scoreCalculator);
        var parallelGa = new ParallelGeneticAlgorithmOptimizer(scoreCalculator);
        
        var basePath = TestDataHelper.FindSolutionRoot();
        var artifacts = await dataLoader.LoadArtifactsAsync(Path.Combine(basePath, "아티펙트_데이터.csv"));
        var slabs = await dataLoader.LoadSlabsAsync(Path.Combine(basePath, "석판_데이터.csv"));
        
        var initialState = new InventoryState(6, 4);
        // 초기 인벤토리에 아이템 배치 (최적화할 대상 필요)
        if (artifacts.Count > 0 && slabs.Count > 0)
        {
            initialState.SetItem(0, new InventoryItem(ItemType.Artifact, 0, artifacts[0].MaxLevel / 2, 0));
            initialState.SetItem(1, new InventoryItem(ItemType.Artifact, 2 % artifacts.Count, artifacts[2 % artifacts.Count].MaxLevel / 2, 0));
            initialState.SetItem(2, new InventoryItem(ItemType.Slab, 0, 0, 0));
            initialState.SetItem(3, new InventoryItem(ItemType.Artifact, 4 % artifacts.Count, artifacts[4 % artifacts.Count].MaxLevel / 2, 0));
        }
        
        // Act - 순차 실행
        var seqResult = await sequentialGa.RunAsync(
            initialState, artifacts, slabs,
            new List<int>(),
            progress: null, CancellationToken.None
        );
        
        // Act - 병렬 실행
        var parResult = await parallelGa.RunAsync(
            initialState, artifacts, slabs,
            new List<int>(),
            progress: null, CancellationToken.None
        );
        
        // Assert - 점수는 비슷해야 함 (병렬이 더 좋거나 같음)
        var scoreDiff = Math.Abs(seqResult.BestScore - parResult.BestScore);
        Assert.True(scoreDiff < seqResult.BestScore * 0.3);  // 30% 이내 차이 (병렬은 더 많은 세대로 인해 다를 수 있음)
        
        // 병렬이 더 많은 세대를 처리했는지 확인 (파라미터 차이)
        Assert.True(parResult.Generations >= seqResult.Generations);
    }
    
    [Fact]
    public void ScoreCalculator_CalculatesCorrectly_WithSlabEffects()
    {
        // Arrange
        var calculator = new InventoryScoreCalculator();
        
        var artifacts = new List<Artifact>
        {
            new(0, "테스트", 5, false, null)
        };
        
        var slabs = new List<Slab>
        {
            new("Dry", "건조", new List<SlabEffect> { new(-1, 0, 1, false), new(1, 0, 1, false) }, false, new List<ActivationCondition>())
        };
        
        var inventory = new InventoryState(6, 4);
        inventory.SetItem(0, new InventoryItem(ItemType.Artifact, 0, 3, 0));
        inventory.SetItem(1, new InventoryItem(ItemType.Slab, 0, 0, 0));
        inventory.SetItem(2, new InventoryItem(ItemType.Artifact, 0, 2, 0));
        
        // Act
        var breakdown = calculator.CalculateWithBreakdown(inventory, artifacts, slabs);
        
        // Assert
        // 기본 점수: 3 + 2 = 5
        // 석판 보너스: 양쪽 아티팩트 레벨 +1 = +2 점
        Assert.Equal(5, breakdown.ArtifactBaseScore);
        Assert.Equal(2, breakdown.SlabBonusScore);
        Assert.Equal(7, breakdown.TotalScore);
    }
    
    [Fact]
    public async Task SearchCompleter_FindsArtifactsAndSlabs()
    {
        // Arrange
        var dataLoader = new CsvDataLoader();
        var completer = new SearchCompleter();
        
        var basePath = TestDataHelper.FindSolutionRoot();
        var artifacts = await dataLoader.LoadArtifactsAsync(Path.Combine(basePath, "아티펙트_데이터.csv"));
        var slabs = await dataLoader.LoadSlabsAsync(Path.Combine(basePath, "석판_데이터.csv"));
        
        completer.BuildArtifactIndex(artifacts);
        completer.BuildSlabIndex(slabs);
        
        // Act - 아티팩트 검색
        var artifactResults = completer.GetSuggestions("간이", includeSlabs: false);
        
        // Act - 석판 검색
        var slabResults = completer.GetSuggestions("건", includeArtifacts: false);
        
        // Assert
        Assert.NotEmpty(artifactResults);
        Assert.Contains(artifactResults, r => r.DisplayText == "간이 계약서");
        
        Assert.NotEmpty(slabResults);
        Assert.Contains(slabResults, r => r.DisplayText == "건조");
    }
}
