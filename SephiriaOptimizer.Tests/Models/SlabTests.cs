using SephiriaOptimizer.Models;

namespace SephiriaOptimizer.Tests.Models;

/// <summary>
/// Slab 데이터 클래스 테스트
/// </summary>
public class SlabTests
{
    [Fact]
    public void Create_Slab_WithoutActivationCondition()
    {
        // Arrange
        var effectMap = new List<SlabEffect>
        {
            new SlabEffect(-1, 0, 1, false),
            new SlabEffect(1, 0, 1, false)
        };
        
        // Act
        var slab = new Slab(
            Id: "Dry",
            Name: "건조",
            EffectMap: effectMap,
            Rotatable: false,
            ActivationConditions: new List<ActivationCondition>()
        );
        
        // Assert
        Assert.Equal("Dry", slab.Id);
        Assert.Equal("건조", slab.Name);
        Assert.Equal(2, slab.EffectMap.Count);
        Assert.False(slab.Rotatable);
        Assert.False(slab.HasActivationCondition);
    }
    
    [Fact]
    public void Create_Slab_WithActivationCondition()
    {
        // Arrange
        var conditions = new List<ActivationCondition>
        {
            new ActivationCondition(ActivationConditionType.BottomRow, "[위치] 최하단")
        };
        
        // Act
        var slab = new Slab(
            Id: "Favor",
            Name: "선의",
            EffectMap: new List<SlabEffect>(),
            Rotatable: false,
            ActivationConditions: conditions
        );
        
        // Assert
        Assert.True(slab.HasActivationCondition);
        Assert.Single(slab.ActivationConditions);
        Assert.Equal(ActivationConditionType.BottomRow, slab.ActivationConditions[0].Type);
    }
    
    [Fact]
    public void Create_Rotatable_Slab()
    {
        // Arrange
        var slab = new Slab(
            Id: "Approximation",
            Name: "근사",
            EffectMap: new List<SlabEffect>(),
            Rotatable: true,
            ActivationConditions: new List<ActivationCondition>()
        );
        
        // Assert
        Assert.True(slab.Rotatable);
    }
}
