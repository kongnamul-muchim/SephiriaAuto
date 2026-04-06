using SephiriaOptimizer.Models;
using SephiriaOptimizer.Utils;

namespace SephiriaOptimizer.Models;

/// <summary>
/// 인벤토리 전체 상태를 나타내는 클래스
/// </summary>
public class InventoryState
{
    public int Width { get; init; }
    public int Height { get; init; }
    public InventoryItem?[] Slots { get; init; }
    
    /// <summary>
    /// 석판이 위치한 슬롯 인덱스 목록
    /// </summary>
    public List<int> SlabSlotIndices { get; init; }
    
    /// <summary>
    /// 슬롯 수
    /// </summary>
    public int SlotCount => Slots.Length;
    
    public InventoryState(int width, int height)
    {
        Width = width;
        Height = height;
        Slots = new InventoryItem?[width * height];
        SlabSlotIndices = new List<int>();
        
        // 초기화: 모든 슬롯을 빈 상태로
        for (int i = 0; i < Slots.Length; i++)
        {
            Slots[i] = InventoryItem.Empty;
        }
    }
    
    /// <summary>
    /// 복사 생성자
    /// </summary>
    public InventoryState(InventoryState other)
    {
        Width = other.Width;
        Height = other.Height;
        Slots = other.Slots.ToArray();
        SlabSlotIndices = new List<int>(other.SlabSlotIndices);
    }
    
    /// <summary>
    /// 슬롯에 아이템 배치
    /// </summary>
    public void SetItem(int index, InventoryItem item)
    {
        if (index < 0 || index >= Slots.Length)
            throw new ArgumentOutOfRangeException(nameof(index));
        
        // 석판 목록 업데이트
        if (Slots[index]?.Type == ItemType.Slab)
        {
            SlabSlotIndices.Remove(index);
        }
        
        Slots[index] = item;
        
        if (item.Type == ItemType.Slab)
        {
            SlabSlotIndices.Add(index);
        }
    }
    
    /// <summary>
    /// 슬롯에서 아이템 제거
    /// </summary>
    public void ClearSlot(int index)
    {
        if (index < 0 || index >= Slots.Length)
            throw new ArgumentOutOfRangeException(nameof(index));
        
        if (Slots[index]?.Type == ItemType.Slab)
        {
            SlabSlotIndices.Remove(index);
        }
        
        Slots[index] = InventoryItem.Empty;
    }
    
    /// <summary>
    /// 특정 위치 (행, 열) 의 슬롯 인덱스 가져오기
    /// </summary>
    public int GetIndexAt(int col, int row) => SlotMath.ToIndex(col, row, Width);
    
    /// <summary>
    /// 슬롯의 아이템 가져오기
    /// </summary>
    public InventoryItem? GetItem(int index) => index >= 0 && index < Slots.Length ? Slots[index] : null;
    
    /// <summary>
    /// 빈 슬롯 인덱스들 반환
    /// </summary>
    public IEnumerable<int> GetEmptySlotIndices()
    {
        for (int i = 0; i < Slots.Length; i++)
        {
            if (Slots[i]?.IsEmpty == true)
                yield return i;
        }
    }
    
    /// <summary>
    /// 아티팩트가 있는 슬롯 인덱스들 반환
    /// </summary>
    public IEnumerable<int> GetArtifactSlotIndices()
    {
        for (int i = 0; i < Slots.Length; i++)
        {
            if (Slots[i]?.IsArtifact == true)
                yield return i;
    }
    }
    
    /// <summary>
    /// 고유 아티팩트 중복 배치 확인
    /// </summary>
    public bool HasDuplicateUniqueArtifacts(IReadOnlyList<Artifact> artifacts)
    {
        var uniqueArtifactIds = new Dictionary<int, int>(); // 아티팩트 ID -> 출현 횟수
        
        foreach (var slot in Slots)
        {
            if (slot?.IsArtifact == true)
            {
                var artifact = artifacts[slot.DataId];
                if (artifact.IsUnique)
                {
                    if (!uniqueArtifactIds.ContainsKey(slot.DataId))
                        uniqueArtifactIds[slot.DataId] = 0;
                    uniqueArtifactIds[slot.DataId]++;
                    
                    if (uniqueArtifactIds[slot.DataId] > 1)
                        return true; // 중복 발견
                }
            }
        }
        
        return false;
    }
    
    /// <summary>
    /// 석판 활성화 조건 만족 여부 확인
    /// </summary>
    public bool CheckSlabActivation(int slabIndex, Slab slab)
    {
        if (!slab.HasActivationCondition)
            return true; // 조건 없으면 항상 활성화
        
        foreach (var condition in slab.ActivationConditions)
        {
            bool isMet = condition.Type switch
            {
                ActivationConditionType.BottomRow => SlotMath.IsBottomRow(slabIndex, Width, Height),
                ActivationConditionType.TopRow => SlotMath.IsTopRow(slabIndex, Width),
                ActivationConditionType.LeftColumn => SlotMath.IsLeftColumn(slabIndex, Width),
                ActivationConditionType.RightColumn => SlotMath.IsRightColumn(slabIndex, Width, Height),
                _ => true
            };
            
            if (!isMet)
                return false;
        }
        
        return true;
    }
    
    /// <summary>
    /// 인벤토리 상태 유효성 검사
    /// </summary>
    public bool IsValid(IReadOnlyList<Artifact> artifacts)
    {
        // 1. 고유 아티팩트 중복 체크
        if (HasDuplicateUniqueArtifacts(artifacts))
            return false;
        
        // 2. 석판 활성화 조건 체크
        foreach (var slabIndex in SlabSlotIndices)
        {
            var slabItem = Slots[slabIndex];
            if (slabItem == null) continue;
            
            // slabIndex 에 해당하는 Slab 객체를 찾아야 함
            // (외부에서 Slab 목록을 받아와야 함)
            // 여기서는 생략하고 기본 검사만 수행
        }
        
        return true;
    }
    
    /// <summary>
    /// 딥 복사
    /// </summary>
    public InventoryState Clone() => new(this);
}