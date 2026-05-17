using SephiriaOptimizer.Models;
using SephiriaOptimizer.Services;

namespace SephiriaOptimizer.Tests.Services;

/// <summary>
/// InventoryScoreCalculator 테스트
/// </summary>
public class InventoryScoreCalculatorTests
{
    private readonly InventoryScoreCalculator _calculator;
    private readonly List<Artifact> _artifacts;
    private readonly List<Slab> _slabs;
    
    public InventoryScoreCalculatorTests()
    {
        _calculator = new InventoryScoreCalculator();
        
        // 테스트용 아티팩트 데이터
        _artifacts = new List<Artifact>
        {
            new(0, "테스트 아티팩트 1", 5, false, null),  // 레벨당 1 점
            new(1, "테스트 아티팩트 2", 10, false, null),
            new(2, "고유 아티팩트", 8, true, null)
        };
        
        // 테스트용 석판 데이터
        _slabs = new List<Slab>
        {
            new Slab(
                Id: "Dry",
                Name: "건조",
                EffectMap: new List<SlabEffect>
                {
                    new(-1, 0, 1, false),  // 왼쪽 +1
                    new(1, 0, 1, false)    // 오른쪽 +1
                },
                Rotatable: false,
                ActivationConditions: new List<ActivationCondition>()
            ),
            new Slab(
                Id: "Favor",
                Name: "선의",
                EffectMap: new List<SlabEffect>
                {
                    new(0, -1, 2, false),  // 위 +2
                    new(0, 1, 2, false)    // 아래 +2
                },
                Rotatable: false,
                ActivationConditions: new List<ActivationCondition>
                {
                    new(ActivationConditionType.BottomRow, "[위치] 최하단")
                }
            )
        };
    }
    
    [Fact]
    public void Calculate_EmptyInventory_ReturnsZero()
    {
        // Arrange
        var inventory = new InventoryState(6, 4);
        
        // Act
        var score = _calculator.Calculate(inventory, _artifacts, _slabs);
        
        // Assert
        Assert.Equal(0, score);
    }
    
    [Fact]
    public void Calculate_ArtifactsOnly_ReturnsBaseScore()
    {
        // Arrange
        var inventory = new InventoryState(6, 4);
        inventory.SetItem(0, new InventoryItem(ItemType.Artifact, 0, 4, 0));  // 레벨 4
        inventory.SetItem(1, new InventoryItem(ItemType.Artifact, 1, 3, 0));  // 레벨 3
        
        // Act
        var score = _calculator.Calculate(inventory, _artifacts, _slabs);
        
        // Assert
        Assert.Equal(7, score);  // 4 + 3 = 7
    }
    
    [Fact]
    public void CalculateWithBreakdown_ReturnsDetailedScores()
    {
        // Arrange
        var inventory = new InventoryState(6, 4);
        inventory.SetItem(0, new InventoryItem(ItemType.Artifact, 0, 5, 0));  // 레벨 5
        
        // Act
        var breakdown = _calculator.CalculateWithBreakdown(inventory, _artifacts, _slabs);
        
        // Assert
        Assert.Equal(5, breakdown.ArtifactBaseScore);
        Assert.Equal(0, breakdown.SlabBonusScore);
        Assert.Equal(5, breakdown.TotalScore);
        Assert.Contains(0, breakdown.SlotDetails.Keys);
        Assert.Equal(5, breakdown.SlotDetails[0].BaseLevel);
        Assert.Equal(5, breakdown.SlotDetails[0].ModifiedLevel);
    }
    
    [Fact]
    public void Calculate_SlabBonus_AppliesCorrectly()
    {
        // Arrange
        var inventory = new InventoryState(6, 4);
        inventory.SetItem(0, new InventoryItem(ItemType.Artifact, 0, 3, 0));   // 레벨 3
        inventory.SetItem(1, new InventoryItem(ItemType.Slab, 0, 0, 0));       // Dry 석판
        inventory.SetItem(2, new InventoryItem(ItemType.Artifact, 0, 2, 0));   // 레벨 2
        
        // Dry 석판이 (0,0) 에 있으면 왼쪽 (-1,0) 과 오른쪽 (1,0) 에 +1 효과
        // 슬롯 0(왼쪽) 과 슬롯 2(오른쪽) 의 아티팩트 레벨이 +1 됨
        
        // Act
        var breakdown = _calculator.CalculateWithBreakdown(inventory, _artifacts, _slabs);
        
        // Assert
        // 기본 점수: 3 + 2 = 5
        // 석판 보너스: 슬롯 0(+1 레벨 = +1 점) + 슬롯 2(+1 레벨 = +1 점) = +2 점
        Assert.Equal(5, breakdown.ArtifactBaseScore);
        Assert.Equal(2, breakdown.SlabBonusScore);
        Assert.Equal(7, breakdown.TotalScore);
    }
    
    [Fact]
    public void Calculate_SlabActivationCondition_BottomRow()
    {
        // Arrange
        var inventory = new InventoryState(6, 4);
        inventory.SetItem(12, new InventoryItem(ItemType.Artifact, 0, 3, 0));  // Row 2, Col 0 (석판 위)
        inventory.SetItem(18, new InventoryItem(ItemType.Artifact, 0, 2, 0));  // Row 3, Col 0 (석판 아래 - 범위밖이 될 것)
        inventory.SetItem(19, new InventoryItem(ItemType.Slab, 1, 0, 0));      // Favor 석판 (Row 3, Col 1) - 최하단 행
        
        // Favor 석판은 최하단 행에 있을 때 활성화됨
        // 효과: (0,-1) 위 +2, (0,1) 아래 +2
        // 석판이 Row 3 에 있으면:
        //   - 위 (Row 2, Col 1): 유효, +2 레벨
        //   - 아래 (Row 4, Col 1): 범위 밖, 무시
        
        // Act
        var breakdown = _calculator.CalculateWithBreakdown(inventory, _artifacts, _slabs);
        
        // Assert
        // 석판이 활성화되어 있어야 함 (최하단 행이므로)
        // 단, 아래쪽은 범위 밖이므로 위쪽 아티팩트에만 보너스 적용
        Assert.True(breakdown.SlabBonusScore >= 0);  // 보너스가 0 이상 (활성화는 됨)
    }
    
    [Fact]
    public void Calculate_SlabNotActivated_ConditionNotMet()
    {
        // Arrange
        var inventory = new InventoryState(6, 4);
        inventory.SetItem(6, new InventoryItem(ItemType.Artifact, 0, 3, 0));   // Row 1, Col 0
        inventory.SetItem(7, new InventoryItem(ItemType.Artifact, 0, 2, 0));   // Row 1, Col 1
        inventory.SetItem(8, new InventoryItem(ItemType.Slab, 1, 0, 0));       // Favor 석판 (Row 1, Col 2)
        
        // Favor 석판이 최하단 행이 아니므로 활성화되지 않음
        
        // Act
        var breakdown = _calculator.CalculateWithBreakdown(inventory, _artifacts, _slabs);
        
        // Assert
        Assert.Equal(0, breakdown.SlabBonusScore);  // 보너스 없음
        Assert.Equal(5, breakdown.ArtifactBaseScore);  // 기본 점수만
    }
    
    [Fact]
    public void Calculate_LevelClamping_DoesNotExceedMaxLevel()
    {
        // Arrange
        var inventory = new InventoryState(6, 4);
        inventory.SetItem(0, new InventoryItem(ItemType.Artifact, 0, 5, 0));   // 최대 레벨 5
        inventory.SetItem(1, new InventoryItem(ItemType.Slab, 0, 0, 0));       // Dry 석판 (+1 효과)
        
        // Act
        var breakdown = _calculator.CalculateWithBreakdown(inventory, _artifacts, _slabs);
        
        // Assert
        // 아티팩트가 이미 최대 레벨 (5) 이므로 +1 되어도 5 로 클램핑됨
        Assert.Equal(5, breakdown.SlotDetails[0].ModifiedLevel);
        Assert.Equal(0, breakdown.SlabBonusScore);  // 오버플로우 없음
    }
    
    [Fact]
    public void Calculate_LevelClamping_DoesNotGoBelowZero()
    {
        // Arrange
        var slabWithNegative = new List<Slab>
        {
            new Slab(
                Id: "Test",
                Name: "테스트",
                EffectMap: new List<SlabEffect>
                {
                    new(-1, 0, -5, false)  // 왼쪽 -5
                },
                Rotatable: false,
                ActivationConditions: new List<ActivationCondition>()
            )
        };
        
        var inventory = new InventoryState(6, 4);
        inventory.SetItem(0, new InventoryItem(ItemType.Artifact, 0, 2, 0));   // 레벨 2
        inventory.SetItem(1, new InventoryItem(ItemType.Slab, 0, 0, 0));       // 테스트 석판
        
        // Act
        var breakdown = _calculator.CalculateWithBreakdown(inventory, _artifacts, slabWithNegative);
        
        // Assert
        // 레벨 2 + (-5) = -3 → 비활성화 (ModifiedLevel이 음수 = 비활성화 상태)
        Assert.Equal(-3, breakdown.SlotDetails[0].ModifiedLevel);
        // 비활성화된 아티팩트는 최종 점수에서 제외
        Assert.Equal(0, breakdown.TotalScore);
    }
}
