namespace SephiriaOptimizer.Models;

/// <summary>
/// 석판 효과 맵의 단일 효과를 나타냄
/// </summary>
public record SlabEffect(
    int OffsetCol,              // 상대 X 좌표 (-1, 0, 1 등)
    int OffsetRow,              // 상대 Y 좌표 (-1, 0, 1 등)
    int Modifier,               // 레벨 보정 값 (+1, -1, +2 등)
    bool IsIgnore               // IGNORE 플래그 (레벨 변동 무시)
);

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
