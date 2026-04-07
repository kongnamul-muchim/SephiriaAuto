using SephiriaOptimizer.Models;
using SephiriaOptimizer.Utils;

namespace SephiriaOptimizer.Tests.Models;

/// <summary>
/// InventoryState 클래스 테스트
/// </summary>
public class InventoryStateTests
{
    [Fact]
    public void Constructor_InitializesWithEmptySlots()
    {
        // Arrange
        int width = 6;
        int height = 4;
        
        // Act
        var inventory = new InventoryState(width, height);
        
        // Assert
        Assert.Equal(24, inventory.SlotCount);
        Assert.Empty(inventory.SlabSlotIndices);
        Assert.All(inventory.Slots, slot => Assert.True(slot?.IsEmpty));
    }
    
    [Fact]
    public void SetItem_PlacesArtifactCorrectly()
    {
        // Arrange
        var inventory = new InventoryState(6, 4);
        var artifact = new InventoryItem(ItemType.Artifact, 0, 4, 0);
        
        // Act
        inventory.SetItem(0, artifact);
        
        // Assert
        Assert.Equal(ItemType.Artifact, inventory.Slots[0]?.Type);
        Assert.Equal(0, inventory.Slots[0]?.DataId);
        Assert.Equal(4, inventory.Slots[0]?.BaseLevel);
    }
    
    [Fact]
    public void SetItem_PlacesSlabAndUpdateList()
    {
        // Arrange
        var inventory = new InventoryState(6, 4);
        var slab = new InventoryItem(ItemType.Slab, 0, 0, 0);
        
        // Act
        inventory.SetItem(5, slab);
        
        // Assert
        Assert.Equal(ItemType.Slab, inventory.Slots[5]?.Type);
        Assert.Contains(5, inventory.SlabSlotIndices);
    }
    
    [Fact]
    public void ClearSlot_RemovesItem()
    {
        // Arrange
        var inventory = new InventoryState(6, 4);
        inventory.SetItem(10, new InventoryItem(ItemType.Artifact, 1, 2, 0));
        
        // Act
        inventory.ClearSlot(10);
        
        // Assert
        Assert.True(inventory.Slots[10]?.IsEmpty);
    }
    
    [Fact]
    public void GetEmptySlotIndices_ReturnsEmptySlots()
    {
        // Arrange
        var inventory = new InventoryState(6, 4);
        inventory.SetItem(0, new InventoryItem(ItemType.Artifact, 0, 4, 0));
        inventory.SetItem(23, new InventoryItem(ItemType.Slab, 0, 0, 0));
        
        // Act
        var emptyIndices = inventory.GetEmptySlotIndices().ToList();
        
        // Assert
        Assert.Equal(22, emptyIndices.Count);  // 24 - 2 = 22
        Assert.DoesNotContain(0, emptyIndices);
        Assert.DoesNotContain(23, emptyIndices);
    }
    
    [Fact]
    public void HasDuplicateUniqueArtifacts_DetectsDuplicates()
    {
        // Arrange
        var artifacts = new List<Artifact>
        {
            new(0, "고유 아티팩트", 5, true, null),   // 고유
            new(1, "비고유 아티팩트", 3, false, null)  // 비고유
        };
        
        var inventory = new InventoryState(6, 4);
        inventory.SetItem(0, new InventoryItem(ItemType.Artifact, 0, 4, 0));  // 고유
        inventory.SetItem(5, new InventoryItem(ItemType.Artifact, 0, 4, 0));  // 동일한 고유 아티팩트 중복
        
        // Act
        var hasDuplicates = inventory.HasDuplicateUniqueArtifacts(artifacts);
        
        // Assert
        Assert.True(hasDuplicates);
    }
    
    [Fact]
    public void HasDuplicateUniqueArtifacts_NoDuplicates()
    {
        // Arrange
        var artifacts = new List<Artifact>
        {
            new(0, "고유 아티팩트 1", 5, true, null),
            new(1, "고유 아티팩트 2", 3, true, null),
            new(2, "비고유 아티팩트", 4, false, null)
        };
        
        var inventory = new InventoryState(6, 4);
        inventory.SetItem(0, new InventoryItem(ItemType.Artifact, 0, 4, 0));  // 고유 1
        inventory.SetItem(5, new InventoryItem(ItemType.Artifact, 1, 3, 0));  // 고유 2 (다른 것)
        inventory.SetItem(10, new InventoryItem(ItemType.Artifact, 2, 4, 0)); // 비고유
        
        // Act
        var hasDuplicates = inventory.HasDuplicateUniqueArtifacts(artifacts);
        
        // Assert
        Assert.False(hasDuplicates);
    }
    
    [Fact]
    public void CheckSlabActivation_BottomRowCondition()
    {
        // Arrange
        var slab = new Slab(
            Id: "Favor",
            Name: "선의",
            EffectMap: new List<SlabEffect>(),
            Rotatable: false,
            ActivationConditions: new List<ActivationCondition>
            {
                new(ActivationConditionType.BottomRow, "[위치] 최하단")
            }
        );
        
        var inventory = new InventoryState(6, 4);
        
        // Act & Assert
        Assert.True(inventory.CheckSlabActivation(18, slab));   // Row 3 (최하단)
        Assert.True(inventory.CheckSlabActivation(23, slab));   // Row 3 (최하단)
        Assert.False(inventory.CheckSlabActivation(12, slab));  // Row 2
        Assert.False(inventory.CheckSlabActivation(0, slab));   // Row 0
    }
    
    [Fact]
    public void Clone_CreatesIndependentCopy()
    {
        // Arrange
        var original = new InventoryState(6, 4);
        original.SetItem(0, new InventoryItem(ItemType.Artifact, 0, 4, 0));
        
        // Act
        var clone = original.Clone();
        clone.SetItem(0, InventoryItem.Empty);  // 원본 수정
        
        // Assert
        Assert.Equal(ItemType.Artifact, original.Slots[0]?.Type);  // 원본은 유지
        Assert.True(clone.Slots[0]?.IsEmpty);  // 복제본만 변경됨
    }
    
    [Fact]
    public void IsValid_WithDuplicateUniqueArtifacts_ReturnsFalse()
    {
        // Arrange
        var artifacts = new List<Artifact>
        {
            new(0, "고유 아티팩트", 5, true, null)
        };
        
        var inventory = new InventoryState(6, 4);
        inventory.SetItem(0, new InventoryItem(ItemType.Artifact, 0, 4, 0));
        inventory.SetItem(5, new InventoryItem(ItemType.Artifact, 0, 4, 0));  // 중복
        
        // Act
        var isValid = inventory.IsValid(artifacts);
        
        // Assert
        Assert.False(isValid);
    }
}
