namespace SephiriaOptimizer.Models;

/// <summary>
/// 아티팩트 데이터를 나타내는 레코드
/// </summary>
public record Artifact(
    int Id,                     // 아티팩트 일련번호
    string Name,                // 아티팩트 이름
    int MaxLevel,               // 최대 레벨
    bool IsUnique,              // 고유 여부 (TRUE = 1 개만 장착)
    string? Constraint          // 제약 조건 (또는 null)
)
{
    /// <summary>
    /// 아티팩트가 고유한지 확인 (중복 장착 불가)
    /// </summary>
    public bool IsUniqueArtifact => IsUnique;
    
    /// <summary>
    /// 제약 조건이 있는지 확인
    /// </summary>
    public bool HasConstraint => !string.IsNullOrEmpty(Constraint);
}
