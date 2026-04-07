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
        Slots = new InventoryItem?[other.Slots.Length];
        Array.Copy(other.Slots, Slots, other.Slots.Length);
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
    public bool CheckSlabActivation(int slotIdx, Slab slabData)
    {
        if (!slabData.HasActivationCondition)
            return true; // 조건 없으면 항상 활성화
        
        foreach (var condition in slabData.ActivationConditions)
        {
            bool isMet = condition.Type switch
            {
                ActivationConditionType.BottomRow => SlotMath.IsBottomRow(slotIdx, Width, Height),
                ActivationConditionType.TopRow => SlotMath.IsTopRow(slotIdx, Width),
                ActivationConditionType.LeftColumn => SlotMath.IsLeftColumn(slotIdx, Width),
                ActivationConditionType.RightColumn => SlotMath.IsRightColumn(slotIdx, Width, Height),
                _ => true
            };
            
            if (!isMet)
                return false;
        }
        
        return true;
    }
    
    /// <summary>
    /// 아티팩트 제약 조건 만족 여부 확인
    /// </summary>
    public bool CheckArtifactConstraint(int slotIdx, Artifact artifact)
    {
        if (!artifact.HasConstraint)
            return true; // 제약 없으면 항상 유효
        
        return artifact.ConstraintType switch
        {
            ArtifactConstraintType.BottomRow => SlotMath.IsBottomRow(slotIdx, Width, Height),
            ArtifactConstraintType.TopRow => SlotMath.IsTopRow(slotIdx, Width),
            ArtifactConstraintType.OnEdge => SlotMath.IsOnEdge(slotIdx, Width, Height),
            ArtifactConstraintType.NotOnEdge => SlotMath.IsNotOnEdge(slotIdx, Width, Height),
            ArtifactConstraintType.BothAdjacentEmpty => SlotMath.AreBothAdjacentEmpty(slotIdx, Width, Height, Slots),
            _ => true
        };
    }
    
    /// <summary>
    /// 아티팩트 제약 조건을 무시할 수 있는지 확인 (IGNORE 석판 효과)
    /// </summary>
    public bool CanIgnoreConstraint(int slotIdx, Artifact artifact, IReadOnlyList<Slab> slabs)
    {
        // 이 아티팩트 주변에 IGNORE 효과가 있는 석판이 있는지 확인
        foreach (var slabIdx in SlabSlotIndices)
        {
            var slabItem = Slots[slabIdx];
            if (slabItem == null) continue;
            if (slabItem.DataId < 0 || slabItem.DataId >= slabs.Count) continue;
            
            var slabData = slabs[slabItem.DataId];
            
            // 활성화되지 않은 석판은 효과 없음
            if (!CheckSlabActivation(slabIdx, slabData))
                continue;
            
            // IGNORE 효과 확인
            foreach (var effect in slabData.EffectMap)
            {
                if (effect.IsIgnore)
                {
                    // 이 IGNORE 효과가 이 아티팩트에 적용되는지 확인
                    var targetIndices = GetTargetSlotIndices(slabIdx, effect);
                    if (targetIndices.Contains(slotIdx))
                        return true; // 제약 무시 가능
                }
            }
        }
        
        return false;
    }
    
    /// <summary>
    /// 석판 효과의 대상 슬롯 인덱스들 반환
    /// </summary>
    private List<int> GetTargetSlotIndices(int slotIdx, SlabEffect effect)
    {
        var result = new List<int>();
        
        // 특수 범위 처리
        if (effect.OffsetCol == SlabEffectCoords.AllColumn && effect.OffsetRow == 0)
        {
            var (col, _) = SlotMath.ToCoord(slotIdx, Width);
            foreach (var idx in SlotMath.GetColumnIndices(col, Width, Height))
                result.Add(idx);
            return result;
        }
        
        if (effect.OffsetCol == 0 && effect.OffsetRow == SlabEffectCoords.AllRow)
        {
            var (_, row) = SlotMath.ToCoord(slotIdx, Width);
            foreach (var idx in SlotMath.GetRowIndices(row, Width))
                result.Add(idx);
            return result;
        }
        
        if (effect.OffsetCol == SlabEffectCoords.SpecialRowBase)
        {
            if (effect.OffsetRow == 0)
            {
                foreach (var idx in SlotMath.GetRowIndices(0, Width))
                    result.Add(idx);
            }
            else if (effect.OffsetRow == 1)
            {
                foreach (var idx in SlotMath.GetRowIndices(Height - 1, Width))
                    result.Add(idx);
            }
            return result;
        }
        
        if (effect.OffsetCol == SlabEffectCoords.Diagonal)
        {
            foreach (var idx in SlotMath.GetDiagonalSlashIndices(slotIdx, Width, Height))
                result.Add(idx);
            return result;
        }
        
        // 일반 상대 좌표
        int targetIndex = SlotMath.ApplyOffset(slotIdx, effect.OffsetCol, effect.OffsetRow, Width, Height);
        if (targetIndex >= 0)
            result.Add(targetIndex);
        
        return result;
    }
    
    /// <summary>
    /// 인벤토리 상태 유효성 검사
    /// </summary>
    public bool IsValid(IReadOnlyList<Artifact> artifacts)
    {
        // 고유 아티팩트 중복은 패널티로 처리 (완전 무효화 아님)
        // 사용자가 의도적으로 여러 개를 풀에 추가했을 수 있음
        return true;
    }
    
    /// <summary>
    /// 석판 목록을 받아서 전체 유효성 검사
    /// </summary>
    public bool IsValid(IReadOnlyList<Artifact> artifacts, IReadOnlyList<Slab> slabs)
    {
        // 고유 아티팩트 중복은 패널티로 처리 (완전 무효화 아님)
        return true;
    }
    
    /// <summary>
    /// 딥 복사
    /// </summary>
    public InventoryState Clone() => new(this);
}