namespace SephiriaOptimizer.Models;

/// <summary>
/// 아티팩트 제약 조건 타입
/// </summary>
public enum ArtifactConstraintType
{
    None,                      // 제약 없음
    BottomRow,                 // 가장 아래 칸
    TopRow,                    // 최상단 칸
    OnEdge,                    // 가장자리 (첫/마지막 행 또는 열)
    NotOnEdge,                 // 안쪽 (가장자리가 아닌)
    BothAdjacentEmpty          // 양쪽 칸이 모두 비어있을 때
}

/// <summary>
/// 아티팩트 데이터를 나타내는 레코드
/// </summary>
public record Artifact(
    int Id,                     // 아티팩트 일련번호
    string Name,                // 아티팩트 이름
    int MaxLevel,               // 최대 레벨
    bool IsUnique,              // 고유 여부 (TRUE = 1 개만 장착)
    string? Constraint,         // 제약 조건 텍스트 (또는 null)
    ArtifactConstraintType ConstraintType = ArtifactConstraintType.None,  // 파싱된 제약 조건 타입
    List<string>? Combo = null  // 콤보 목록 (CSV의 콤보 필드, 복수 가능)
)
{
    /// <summary>
    /// 아티팩트가 고유한지 확인 (중복 장착 불가)
    /// </summary>
    public bool IsUniqueArtifact => IsUnique;
    
    /// <summary>
    /// 제약 조건이 있는지 확인
    /// </summary>
    public bool HasConstraint => ConstraintType != ArtifactConstraintType.None;

    /// <summary>
    /// 하얀 종이 아티펙트인지 확인
    /// </summary>
    public bool IsWhitePaper => Name == "하얀 종이";

    /// <summary>
    /// 캘세더니 열쇠 아티펙트인지 확인
    /// </summary>
    public bool IsCaldrayKey => Name == "캘세더니 열쇠";

    /// <summary>
    /// 차가운 자물쇠 아티펙트인지 확인
    /// </summary>
    public bool IsColdLock => Name == "차가운 자물쇠";
    
    /// <summary>
    /// 제약 조건 문자열을 타입으로 파싱
    /// </summary>
    public static ArtifactConstraintType ParseConstraint(string? constraint)
    {
        if (string.IsNullOrEmpty(constraint))
            return ArtifactConstraintType.None;
        
        // FALSE 또는 FALSE와 유사한 값은 제약 없음
        if (constraint.ToUpper() == "FALSE" || constraint.ToUpper() == "NONE")
            return ArtifactConstraintType.None;
        
        // 위치 기반 제약
        if (constraint.Contains("가장 아래"))
            return ArtifactConstraintType.BottomRow;
        
        if (constraint.Contains("최상단"))
            return ArtifactConstraintType.TopRow;
        
        if (constraint.Contains("가장자리에"))
            return ArtifactConstraintType.OnEdge;
        
        if (constraint.Contains("안쪽에"))
            return ArtifactConstraintType.NotOnEdge;
        
        if (constraint.Contains("양쪽"))
            return ArtifactConstraintType.BothAdjacentEmpty;
        
        return ArtifactConstraintType.None;
    }
}
