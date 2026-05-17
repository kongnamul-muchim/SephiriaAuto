using SephiriaOptimizer.Models;
using SephiriaOptimizer.Services;

namespace SephiriaOptimizer.Tests.Services;

/// <summary>
/// CSV 데이터 로더 테스트
/// </summary>
public class CsvDataLoaderTests
{
    private readonly string _artifactsCsvPath;
    private readonly string _slabsCsvPath;
    
    public CsvDataLoaderTests()
    {
        // 테스트 데이터 경로 설정 - SephiriaAuto 루트 폴더의 CSV 파일 사용
        // 환경 변수나 고정 경로 사용
        var sephiriaAutoRoot = @"C:\Users\user\OneDrive\Desktop\SephiriaAuto";
        _artifactsCsvPath = Path.Combine(sephiriaAutoRoot, "아티펙트_데이터.csv");
        _slabsCsvPath = Path.Combine(sephiriaAutoRoot, "석판_데이터.csv");
    }
    
    [Fact]
    public async Task LoadArtifactsAsync_FileExists_ReturnsListOfArtifacts()
    {
        // Arrange
        var loader = new CsvDataLoader();
        
        // Act
        var artifacts = await loader.LoadArtifactsAsync(_artifactsCsvPath);
        
        // Assert
        Assert.NotNull(artifacts);
        Assert.NotEmpty(artifacts);
    }
    
    [Fact]
    public async Task LoadArtifactsAsync_ContainsExpectedArtifacts()
    {
        // Arrange
        var loader = new CsvDataLoader();
        
        // Act
        var artifacts = await loader.LoadArtifactsAsync(_artifactsCsvPath);
        
        // Assert
        var first = artifacts.FirstOrDefault(a => a.Name == "간이 계약서");
        Assert.NotNull(first);
        Assert.Equal(4, first.MaxLevel);
        Assert.True(first.IsUnique);
    }
    
    [Fact]
    public async Task LoadArtifactsAsync_UniqueAndNonUnique_Exists()
    {
        // Arrange
        var loader = new CsvDataLoader();
        
        // Act
        var artifacts = await loader.LoadArtifactsAsync(_artifactsCsvPath);
        
        // Assert
        var uniqueCount = artifacts.Count(a => a.IsUnique);
        var nonUniqueCount = artifacts.Count(a => !a.IsUnique);
        
        Assert.True(uniqueCount > 0);
        Assert.True(nonUniqueCount > 0);
    }
    
    [Fact]
    public async Task LoadSlabsAsync_FileExists_ReturnsListOfSlabs()
    {
        // Arrange
        var loader = new CsvDataLoader();
        
        // Act
        var slabs = await loader.LoadSlabsAsync(_slabsCsvPath);
        
        // Assert
        Assert.NotNull(slabs);
        Assert.NotEmpty(slabs);
    }
    
    [Fact]
    public async Task LoadSlabsAsync_ContainsExpectedSlabs()
    {
        // Arrange
        var loader = new CsvDataLoader();
        
        // Act
        var slabs = await loader.LoadSlabsAsync(_slabsCsvPath);
        
        // Assert
        var dry = slabs.FirstOrDefault(s => s.Id == "Dry");
        Assert.NotNull(dry);
        Assert.Equal("건조", dry.Name);
        Assert.False(dry.Rotatable);
    }
    
    [Fact]
    public async Task LoadSlabsAsync_EffectMap_ParsedCorrectly()
    {
        // Arrange
        var loader = new CsvDataLoader();
        
        // Act
        var slabs = await loader.LoadSlabsAsync(_slabsCsvPath);
        
        // Assert
        var dry = slabs.FirstOrDefault(s => s.Id == "Dry");
        Assert.NotNull(dry);
        Assert.Equal(2, dry.EffectMap.Count);
        
        // (0,-1):+1 과 (0,1):+1 확인 (CSV 데이터 기준)
        Assert.Contains(dry.EffectMap, e => e.OffsetCol == 0 && e.OffsetRow == -1 && e.Modifier == 1);
        Assert.Contains(dry.EffectMap, e => e.OffsetCol == 0 && e.OffsetRow == 1 && e.Modifier == 1);
    }
    
    [Fact]
    public async Task LoadSlabsAsync_ActivationCondition_ParsedCorrectly()
    {
        // Arrange
        var loader = new CsvDataLoader();
        
        // Act
        var slabs = await loader.LoadSlabsAsync(_slabsCsvPath);
        
        // Assert
        var favor = slabs.FirstOrDefault(s => s.Id == "Favor");
        Assert.NotNull(favor);
        Assert.True(favor.HasActivationCondition);
        Assert.Contains(favor.ActivationConditions, c => c.Type == ActivationConditionType.BottomRow);
    }
    
    [Fact]
    public async Task LoadSlabsAsync_RotatableSlab_Exists()
    {
        // Arrange
        var loader = new CsvDataLoader();
        
        // Act
        var slabs = await loader.LoadSlabsAsync(_slabsCsvPath);
        
        // Assert
        var rotatableSlabs = slabs.Where(s => s.Rotatable).ToList();
        Assert.NotEmpty(rotatableSlabs);
        
        var approx = rotatableSlabs.FirstOrDefault(s => s.Id == "Approximation");
        Assert.NotNull(approx);
        Assert.Equal("근사", approx.Name);
    }
}
