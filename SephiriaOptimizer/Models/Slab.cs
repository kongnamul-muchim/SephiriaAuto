namespace SephiriaOptimizer.Models;

/// <summary>
/// 석판 효과의 특수 범위 좌표
/// </summary>
public static class SlabEffectCoords
{
    // 일반 좌표는 실제 숫자 사용 (-1, 0, 1 등)
    
    // 특수 범위 좌표
    public const int AllColumn = 999;       // 열 전체 (ALL,0)
    public const int AllRow = 999;          // 행 전체 (0,ALL) 또는 (0,ROW_ALL)
    public const int SpecialRowBase = 888;  // TOP_ROW, BOTTOM_ROW 기준
    public const int Diagonal = 777;        // 대각선
    
    // TOP_ROW: (888, 0)
    public static (int col, int row) TopRow => (SpecialRowBase, 0);
    // BOTTOM_ROW: (888, 1)
    public static (int col, int row) BottomRow => (SpecialRowBase, 1);
    // DIAG_LINE_SLASH: (777, 0)
    public static (int col, int row) DiagonalSlash => (Diagonal, 0);
    // 열 전체: (999, 0)
    public static (int col, int row) ColumnAll => (AllColumn, 0);
    // 행 전체: (0, 999)
    public static (int col, int row) RowAll => (0, AllRow);
    // 전체: (999, 999)
    public static (int col, int row) All => (AllColumn, AllRow);
}

/// <summary>
/// 석판 효과 맵의 단일 효과를 나타냄
/// </summary>
public record SlabEffect(
    int OffsetCol,              // 상대 X 좌표 (-1, 0, 1 등, 또는 SlabEffectCoords 특수 값)
    int OffsetRow,              // 상대 Y 좌표 (-1, 0, 1 등, 또는 SlabEffectCoords 특수 값)
    int Modifier,               // 레벨 보정 값 (+1, -1, +2 등)
    bool IsIgnore               // IGNORE 플래그 (레벨 변동 무시)
)
{
    /// <summary>
    /// 특수 범위인지 확인
    /// </summary>
    public bool IsSpecialRange => 
        OffsetCol == SlabEffectCoords.AllColumn || 
        OffsetRow == SlabEffectCoords.AllRow ||
        OffsetCol == SlabEffectCoords.SpecialRowBase ||
        OffsetCol == SlabEffectCoords.Diagonal;
}

/// <summary>
/// 석판 활성화 조건 타입
/// </summary>
public enum ActivationConditionType
{
    None,                       // 조건 없음
    BottomRow,                  // 최하단
    TopRow,                     // 최상단
    LeftColumn,                 // 왼쪽 끝
    RightColumn                 // 오른쪽 끝
}

/// <summary>
/// 석판 활성화 조건
/// </summary>
public record ActivationCondition(
    ActivationConditionType Type,
    string OriginalText         // 원본 조건 텍스트
);

/// <summary>
/// 석판 데이터를 나타내는 레코드
/// </summary>
public record Slab(
    string Id,                  // 영문 ID (Dry, Approximation 등)
    string Name,                // 한글 이름 (건조, 근사 등)
    List<SlabEffect> EffectMap, // 효과 맵
    bool Rotatable,             // 회전 가능 여부
    List<ActivationCondition> ActivationConditions  // 활성화 조건 목록
)
{
    /// <summary>
    /// 활성화 조건이 있는지 확인
    /// </summary>
    public bool HasActivationCondition => ActivationConditions.Any(c => c.Type != ActivationConditionType.None);
}
