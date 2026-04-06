namespace SephiriaOptimizer.Models;

/// <summary>
/// 인벤토리 아이템 타입
/// </summary>
public enum ItemType
{
    None,       // 빈 슬롯
    Artifact,   // 아티팩트
    Slab        // 석판
}

/// <summary>
/// 인벤토리 슬롯에 담긴 아이템
/// </summary>
public record InventoryItem(
    ItemType Type,          // 아이템 타입
    int DataId,             // 아티팩트/석판 ID
    int Level,              // 아티팩트 레벨 (석판은 0)
    int Rotation = 0        // 석판 회전 상태 (0~3, 시계방향)
)
{
    /// <summary>
    /// 빈 슬롯인지 확인
    /// </summary>
    public bool IsEmpty => Type == ItemType.None;
    
    /// <summary>
    /// 아티팩트인지 확인
    /// </summary>
    public bool IsArtifact => Type == ItemType.Artifact;
    
    /// <summary>
    /// 석판인지 확인
    /// </summary>
    public bool IsSlab => Type == ItemType.Slab;
    
    /// <summary>
    /// 빈 슬롯 생성
    /// </summary>
    public static InventoryItem Empty => new(ItemType.None, -1, 0, 0);
}
