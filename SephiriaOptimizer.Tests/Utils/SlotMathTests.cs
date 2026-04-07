using SephiriaOptimizer.Models;
using SephiriaOptimizer.Utils;

namespace SephiriaOptimizer.Tests.Utils;

/// <summary>
/// SlotMath 유틸리티 테스트
/// </summary>
public class SlotMathTests
{
    [Fact]
    public void ToIndex_ConvertsCorrectly()
    {
        // Arrange
        int width = 6;
        
        // Act & Assert
        Assert.Equal(0, SlotMath.ToIndex(0, 0, width));    // 좌상단
        Assert.Equal(5, SlotMath.ToIndex(5, 0, width));    // 우상단
        Assert.Equal(6, SlotMath.ToIndex(0, 1, width));    // 2 행 왼쪽
        Assert.Equal(23, SlotMath.ToIndex(5, 3, width));   // 우하단 (6x4)
    }
    
    [Fact]
    public void ToCoord_ConvertsCorrectly()
    {
        // Arrange
        int width = 6;
        
        // Act & Assert
        Assert.Equal((0, 0), SlotMath.ToCoord(0, width));
        Assert.Equal((5, 0), SlotMath.ToCoord(5, width));
        Assert.Equal((0, 1), SlotMath.ToCoord(6, width));
        Assert.Equal((5, 3), SlotMath.ToCoord(23, width));
    }
    
    [Fact]
    public void ApplyOffset_ReturnsCorrectIndex()
    {
        // Arrange
        int width = 6;
        int height = 4;
        int centerIndex = 7; // (1, 1)
        
        // Act & Assert
        Assert.Equal(6, SlotMath.ApplyOffset(centerIndex, -1, 0, width, height));   // 왼쪽
        Assert.Equal(8, SlotMath.ApplyOffset(centerIndex, 1, 0, width, height));    // 오른쪽
        Assert.Equal(1, SlotMath.ApplyOffset(centerIndex, 0, -1, width, height));   // 위
        Assert.Equal(13, SlotMath.ApplyOffset(centerIndex, 0, 1, width, height));   // 아래
    }
    
    [Fact]
    public void ApplyOffset_ReturnsMinusOne_WhenOutOfRange()
    {
        // Arrange
        int width = 6;
        int height = 4;
        int centerIndex = 0; // 좌상단
        
        // Act & Assert
        Assert.Equal(-1, SlotMath.ApplyOffset(centerIndex, -1, 0, width, height));  // 왼쪽으로 벗어나기
        Assert.Equal(-1, SlotMath.ApplyOffset(centerIndex, 0, -1, width, height));  // 위로 벗어나기
    }
    
    [Fact]
    public void IsBottomRow_WorksCorrectly()
    {
        // Arrange
        int width = 6;
        int height = 4;
        
        // Act & Assert
        Assert.True(SlotMath.IsBottomRow(18, width, height));   // Row 3 (마지막)
        Assert.True(SlotMath.IsBottomRow(23, width, height));   // Row 3 (우하단)
        Assert.False(SlotMath.IsBottomRow(12, width, height));  // Row 2
        Assert.False(SlotMath.IsBottomRow(0, width, height));   // Row 0
    }
    
    [Fact]
    public void IsLeftColumn_WorksCorrectly()
    {
        // Arrange
        int width = 6;
        
        // Act & Assert
        Assert.True(SlotMath.IsLeftColumn(0, width));     // Col 0
        Assert.True(SlotMath.IsLeftColumn(6, width));     // Col 0, Row 1
        Assert.False(SlotMath.IsLeftColumn(1, width));    // Col 1
        Assert.False(SlotMath.IsLeftColumn(5, width));    // Col 5 (오른쪽)
    }
    
    [Fact]
    public void GetRowIndices_ReturnsAllIndicesInRow()
    {
        // Arrange
        int width = 6;
        
        // Act
        var indices = SlotMath.GetRowIndices(1, width).ToList();
        
        // Assert
        Assert.Equal(new[] { 6, 7, 8, 9, 10, 11 }, indices);
    }
    
    [Fact]
    public void CalculateInventorySize_WithExtraSlots()
    {
        // Act
        var (width1, height1, _) = SlotMath.CalculateInventorySize(0);    // 기본
        var (width2, height2, _) = SlotMath.CalculateInventorySize(6);    // 6 칸 추가
        var (width3, height3, _) = SlotMath.CalculateInventorySize(10);   // 10 칸 추가
        
        // Assert
        Assert.Equal(6, width1);
        Assert.Equal(4, height1);
        
        Assert.Equal(6, width2);
        Assert.Equal(5, height2);  // 24 + 6 = 30 / 6 = 5 행
        
        Assert.Equal(6, width3);
        Assert.Equal(6, height3);  // 24 + 10 = 34 / 6 = 5.67 → 6 행
    }
}
