using SephiriaOptimizer.Models;

namespace SephiriaOptimizer.Models;

public enum ItemType
{
    None,
    Artifact,
    Slab
}

/// <summary>
/// 인벤토리 슬롯에 담긴 아이템
/// </summary>
public record InventoryItem(
    ItemType Type,
    int DataId,
    int BaseLevel,          // 기본 레벨 (사용자 설정)
    int Rotation = 0,
    string? UserCombo = null,  // 사용자 정의 콤보 (하얀 종이, 캘세더니 열쇠만 설정 가능)
    bool IsFixed = false    // ★ 고정 여부 (true면 재배치되지 않음)
)
{
    public bool IsEmpty => Type == ItemType.None;
    public bool IsArtifact => Type == ItemType.Artifact;
    public bool IsSlab => Type == ItemType.Slab;
    
    public static InventoryItem Empty => new(ItemType.None, -1, 0, 0);
}
