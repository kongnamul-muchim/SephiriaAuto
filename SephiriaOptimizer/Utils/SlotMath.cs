namespace SephiriaOptimizer.Utils;

/// <summary>
/// 인벤토리 슬롯 인덱스 계산 유틸리티
/// </summary>
public static class SlotMath
{
    /// <summary>
    /// 2D 좌표를 1D 인덱스로 변환
    /// </summary>
    public static int ToIndex(int col, int row, int width)
    {
        if (col < 0 || col >= width)
            throw new ArgumentOutOfRangeException(nameof(col), $"열 범위를 벗어났습니다: {col} (0-{width - 1})");
        if (row < 0)
            throw new ArgumentOutOfRangeException(nameof(row), $"행은 0 이상이어야 합니다: {row}");
        
        return row * width + col;
    }
    
    /// <summary>
    /// 1D 인덱스를 2D 좌표로 변환
    /// </summary>
    public static (int col, int row) ToCoord(int index, int width)
    {
        if (index < 0)
            throw new ArgumentOutOfRangeException(nameof(index), $"인덱스는 0 이상이어야 합니다: {index}");
        
        return (index % width, index / width);
    }
    
    /// <summary>
    /// 중심 슬롯에 상대 오프셋을 적용한 새 인덱스 반환
    /// </summary>
    /// <param name="centerIndex">중심 슬롯 인덱스</param>
    /// <param name="offsetCol">열 오프셋</param>
    /// <param name="offsetRow">행 오프셋</param>
    /// <param name="width">인벤토리 너비</param>
    /// <param name="height">인벤토리 높이</param>
    /// <returns>대상 슬롯 인덱스, 범위를 벗어나면 -1</returns>
    public static int ApplyOffset(int centerIndex, int offsetCol, int offsetRow, int width, int height)
    {
        var (col, row) = ToCoord(centerIndex, width);
        var newCol = col + offsetCol;
        var newRow = row + offsetRow;
        
        // 범위 확인
        if (newCol < 0 || newCol >= width || newRow < 0 || newRow >= height)
            return -1;
        
        return ToIndex(newCol, newRow, width);
    }
    
    /// <summary>
    /// 특정 행의 모든 슬롯 인덱스 반환
    /// </summary>
    public static IEnumerable<int> GetRowIndices(int row, int width)
    {
        for (int col = 0; col < width; col++)
        {
            yield return ToIndex(col, row, width);
        }
    }
    
    /// <summary>
    /// 특정 열의 모든 슬롯 인덱스 반환
    /// </summary>
    public static IEnumerable<int> GetColumnIndices(int col, int width, int height)
    {
        for (int row = 0; row < height; row++)
        {
            yield return ToIndex(col, row, width);
        }
    }
    
    /// <summary>
    /// 주어진 슬롯이 최하단 행인지 확인
    /// </summary>
    public static bool IsBottomRow(int index, int width, int height)
    {
        var (_, row) = ToCoord(index, width);
        return row == height - 1;
    }
    
    /// <summary>
    /// 주어진 슬롯이 최상단 행인지 확인
    /// </summary>
    public static bool IsTopRow(int index, int width)
    {
        var (_, row) = ToCoord(index, width);
        return row == 0;
    }
    
    /// <summary>
    /// 주어진 슬롯이 왼쪽 끝 열인지 확인
    /// </summary>
    public static bool IsLeftColumn(int index, int width)
    {
        var (col, _) = ToCoord(index, width);
        return col == 0;
    }
    
    /// <summary>
    /// 주어진 슬롯이 오른쪽 끝 열인지 확인
    /// </summary>
    public static bool IsRightColumn(int index, int width, int height)
    {
        var (col, _) = ToCoord(index, width);
        return col == width - 1;
    }
    
    /// <summary>
    /// 대각선 라인 (오른쪽 상단 방향) 인덱스들 반환
    /// </summary>
    public static IEnumerable<int> GetDiagonalSlashIndices(int centerIndex, int width, int height)
    {
        var (col, row) = ToCoord(centerIndex, width);
        
        // 왼쪽 아래로 확장
        int c = col, r = row;
        while (c >= 0 && r < height)
        {
            yield return ToIndex(c, r, width);
            c--;
            r++;
        }
        
        // 오른쪽 위로 확장
        c = col + 1;
        r = row - 1;
        while (c < width && r >= 0)
        {
            yield return ToIndex(c, r, width);
            c++;
            r--;
        }
    }
    
    /// <summary>
    /// 인벤토리 크기 계산 (기본 6x4, 확장 가능)
    /// </summary>
    public static (int width, int height) CalculateInventorySize(int extraSlots = 0)
    {
        const int BaseWidth = 6;
        const int BaseHeight = 4;
        const int BaseSlots = BaseWidth * BaseHeight; // 24
        
        var totalSlots = BaseSlots + extraSlots;
        var height = (int)Math.Ceiling((double)totalSlots / BaseWidth);
        
        return (BaseWidth, height);
    }
}
