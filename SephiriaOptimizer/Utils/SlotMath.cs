using SephiriaOptimizer.Models;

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
    /// 주어진 슬롯이 인벤토리 가장자리인지 확인 (첫/마지막 행 또는 열)
    /// </summary>
    public static bool IsOnEdge(int index, int width, int height)
    {
        var (col, row) = ToCoord(index, width);
        return col == 0 || col == width - 1 || row == 0 || row == height - 1;
    }
    
    /// <summary>
    /// 주어진 슬롯이 인벤토리 안쪽인지 확인 (가장자리가 아닌)
    /// </summary>
    public static bool IsNotOnEdge(int index, int width, int height)
    {
        return !IsOnEdge(index, width, height);
    }
    
    /// <summary>
    /// 양쪽 칸이 모두 비어있는지 확인 (좌우 모두 빈 슬롯)
    /// </summary>
    public static bool AreBothAdjacentEmpty(int index, int width, int height, InventoryItem?[] slots)
    {
        var (col, row) = ToCoord(index, width);
        
        // 왼쪽 칸이 비어있는지
        bool leftEmpty = col > 0 && (slots[index - 1]?.IsEmpty ?? true);
        
        // 오른쪽 칸이 비어있는지
        bool rightEmpty = col < width - 1 && (slots[index + 1]?.IsEmpty ?? true);
        
        return leftEmpty && rightEmpty;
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
    /// 인벤토리 크기 계산 (기본 24 칸, 1 칸씩 증가)
    /// 왼쪽 아래부터 1 칸씩 추가
    /// </summary>
    public static (int width, int height, int[] extraSlots) CalculateInventorySize(int extraSlots = 0)
    {
        const int BaseWidth = 6;
        const int BaseHeight = 4;
        const int BaseSlots = 24;
        const int MaxExtraSlots = 18;  // 최대 42 슬롯
        
        var actualExtraSlots = Math.Min(extraSlots, MaxExtraSlots);
        var totalSlots = BaseSlots + actualExtraSlots;
        var height = BaseHeight + (actualExtraSlots / BaseWidth);
        if (actualExtraSlots % BaseWidth > 0)
            height++;
        
        // 추가 슬롯 인덱스 (왼쪽 아래부터)
        var extraSlotIndices = new List<int>();
        for (int i = 0; i < actualExtraSlots; i++)
        {
            extraSlotIndices.Add(BaseSlots + i);
        }
        
        return (BaseWidth, height, extraSlotIndices.ToArray());
    }
    
    /// <summary>
    /// 석판 효과의 대상 슬롯 인덱스들을 반환 (중앙 집중식, 3군데 중복 제거)
    /// </summary>
    /// <param name="slotIdx">석판이 위치한 슬롯 인덱스</param>
    /// <param name="effect">석판 효과</param>
    /// <param name="width">인벤토리 너비</param>
    /// <param name="height">인벤토리 높이</param>
    /// <returns>영향을 받는 슬롯 인덱스들</returns>
    public static IEnumerable<int> GetTargetSlotIndices(int slotIdx, SlabEffect effect, int width, int height, int rotation = 0)
    {
        // 회전 적용 (0=기본, 1=90, 2=180, 3=270)
        if (rotation != 0)
            effect = RotateEffect(effect, rotation);
        
        if (effect.OffsetCol == SlabEffectCoords.AllColumn && effect.OffsetRow == 0)
        {
            var (col, _) = ToCoord(slotIdx, width);
            foreach (var idx in GetColumnIndices(col, width, height))
                yield return idx;
            yield break;
        }
        
        if (effect.OffsetCol == 0 && effect.OffsetRow == SlabEffectCoords.AllRow)
        {
            var (_, row) = ToCoord(slotIdx, width);
            foreach (var idx in GetRowIndices(row, width))
                yield return idx;
            yield break;
        }
        
        if (effect.OffsetCol == SlabEffectCoords.SpecialRowBase)
        {
            if (effect.OffsetRow == 0)
            {
                foreach (var idx in GetRowIndices(0, width))
                    yield return idx;
                yield break;
            }
            else if (effect.OffsetRow == 1)
            {
                foreach (var idx in GetRowIndices(height - 1, width))
                    yield return idx;
                yield break;
            }
        }
        
        if (effect.OffsetCol == SlabEffectCoords.Diagonal)
        {
            foreach (var idx in GetDiagonalSlashIndices(slotIdx, width, height))
                yield return idx;
            yield break;
        }
        
        int targetIndex = ApplyOffset(slotIdx, effect.OffsetCol, effect.OffsetRow, width, height);
        
        if (targetIndex >= 0)
            yield return targetIndex;
    }
    
    /// <summary>
    /// 석판 효과 좌표에 회전 적용
    /// 0=0도, 1=90도, 2=180도, 3=270도 (시계방향)
    /// </summary>
    private static SlabEffect RotateEffect(SlabEffect effect, int rotation)
    {
        if (rotation == 0) return effect;
        
        int col = effect.OffsetCol;
        int row = effect.OffsetRow;
        bool isSpecial = effect.IsSpecialRange;
        
        // 특수 범위 회전 처리
        if (isSpecial)
        {
            // (ALL, 0) 열전체 ↔ (0, ALL) 행전체
            if (col == SlabEffectCoords.AllColumn && row == 0)
            {
                if (rotation == 1 || rotation == 3)
                    return new SlabEffect(0, SlabEffectCoords.AllRow, effect.Modifier, effect.IsIgnore);
            }
            if (col == 0 && row == SlabEffectCoords.AllRow)
            {
                if (rotation == 1 || rotation == 3)
                    return new SlabEffect(SlabEffectCoords.AllColumn, 0, effect.Modifier, effect.IsIgnore);
            }
            // TOP_ROW / BOTTOM_ROW — 회전 시 절대 위치 유지 또는 변경?
            // 일단 회전 불가 석판에서만 사용되므로 그냥 반환
            return effect;
        }
        
        // 일반 좌표 회전: 시계방향 90도 = (col, row) → (-row, col)
        (int newCol, int newRow) = rotation switch
        {
            1 => (-row, col),   // 90 CW
            2 => (-col, -row),  // 180
            3 => (row, -col),   // 270 CW
            _ => (col, row)
        };
        
        return new SlabEffect(newCol, newRow, effect.Modifier, effect.IsIgnore);
    }
    
    /// <summary>
    /// 주어진 인덱스가 유효한 슬롯인지 확인
    /// </summary>
    public static bool IsValidSlot(int index, int width, int height, int[] extraSlotIndices)
    {
        var (col, row) = ToCoord(index, width);
        if (row >= height) return false;
        
        // 마지막 행이 불완전한 경우
        if (row == height - 1 && extraSlotIndices.Length > 0)
        {
            var lastRowStart = (height - 1) * width;
            var lastRowSlots = extraSlotIndices.Length % width;
            if (lastRowSlots == 0) lastRowSlots = width;
            if (col >= lastRowSlots) return false;
        }
        
        return true;
    }
}
