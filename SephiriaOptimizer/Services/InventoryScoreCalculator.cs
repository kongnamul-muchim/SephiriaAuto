using SephiriaOptimizer.Models;
using SephiriaOptimizer.Utils;

namespace SephiriaOptimizer.Services;

/// <summary>
/// 인벤토리 점수를 계산하는 서비스
/// </summary>
public interface IScoreCalculator
{
    /// <summary>
    /// 인벤토리의 총점수를 계산합니다
    /// </summary>
    double Calculate(InventoryState inventory, IReadOnlyList<Artifact> artifacts, IReadOnlyList<Slab> slabs);
    
    /// <summary>
    /// 각 슬롯별 상세 점수를 계산합니다
    /// </summary>
    ScoreBreakdown CalculateWithBreakdown(InventoryState inventory, IReadOnlyList<Artifact> artifacts, IReadOnlyList<Slab> slabs);
}

/// <summary>
/// 점수 계산 상세 내역
/// </summary>
public record ScoreBreakdown(
    double TotalScore,                    // 총 점수
    double ArtifactBaseScore,             // 아티팩트 기본 점수
    double SlabBonusScore,                // 석판 보너스 점수
    double ConstraintPenalty,             // 제약 조건 페널티
    Dictionary<int, SlotScoreDetail> SlotDetails  // 슬롯별 상세
);

/// <summary>
/// 개별 슬롯의 점수 상세
/// </summary>
public record SlotScoreDetail(
    int SlotIndex,
    int ArtifactId,
    int BaseLevel,           // 기본 레벨
    int ModifiedLevel,       // 석판 효과 적용 후 레벨
    double BaseScore,        // 기본 점수
    double SlabBonus,        // 석판 보너스
    bool ConstraintSatisfied = true,  // 제약 조건 충족 여부
    bool CanIgnoreConstraint = false  // IGNORE 효과로 제약 무시 가능 여부
);

/// <summary>
/// 인벤토리 점수 계산기 구현
/// </summary>
public class InventoryScoreCalculator : IScoreCalculator
{
    /// <summary>
    /// 아티팩트 레벨당 기본 점수 (게임 밸런스에 따라 조정 필요)
    /// </summary>
    private const double BaseScorePerLevel = 1.0;
    
    public double Calculate(InventoryState inventory, IReadOnlyList<Artifact> artifacts, IReadOnlyList<Slab> slabs)
    {
        var breakdown = CalculateWithBreakdown(inventory, artifacts, slabs);
        return breakdown.TotalScore;
    }
    
    public ScoreBreakdown CalculateWithBreakdown(InventoryState inventory, IReadOnlyList<Artifact> artifacts, IReadOnlyList<Slab> slabs)
    {
        double artifactBaseScore = 0;
        double slabBonusScore = 0;
        double constraintPenalty = 0;
        var slotDetails = new Dictionary<int, SlotScoreDetail>();
        
        // 1. 아티팩트 기본 점수 계산
        foreach (var index in inventory.GetArtifactSlotIndices())
        {
            var item = inventory.Slots[index];
            if (item == null) continue;
            
            var artifact = artifacts[item.DataId];
            
            // 제약 조건 체크
            bool constraintSatisfied = true;
            bool canIgnore = false;
            
            if (artifact.HasConstraint)
            {
                // IGNORE 효과로 제약 무시 가능한지 확인
                canIgnore = inventory.CanIgnoreConstraint(index, artifact, slabs);
                
                if (!canIgnore)
                {
                    constraintSatisfied = inventory.CheckArtifactConstraint(index, artifact);
                }
            }
            
            double baseScore = GetArtifactEffect(artifact, item.BaseLevel);
            
            // 제약 조건 미충족 시 페널티 (점수의 50% 감점)
            if (!constraintSatisfied)
            {
                constraintPenalty += baseScore * 0.5;
                baseScore *= 0.5; // 점수 50% 감점
            }
            
            artifactBaseScore += baseScore;
            
            slotDetails[index] = new SlotScoreDetail(
                SlotIndex: index,
                ArtifactId: item.DataId,
                BaseLevel: item.BaseLevel,
                ModifiedLevel: item.BaseLevel,
                BaseScore: baseScore,
                SlabBonus: 0,
                ConstraintSatisfied: constraintSatisfied,
                CanIgnoreConstraint: canIgnore
            );
        }
        
        // 2. 석판 효과 적용
        foreach (var slotIdx in inventory.SlabSlotIndices)
        {
            var slabInventoryItem = inventory.Slots[slotIdx];
            if (slabInventoryItem == null) continue;
            
            var slabData = slabs[slabInventoryItem.DataId];
            
            // 활성화 조건 확인
            if (!inventory.CheckSlabActivation(slotIdx, slabData))
                continue;  // 활성화되지 않은 석판은 효과 없음
            
            // 석판 효과 적용
            foreach (var effect in slabData.EffectMap)
            {
                var targetIndices = GetTargetSlotIndices(slotIdx, effect, inventory);
                
                foreach (var targetIndex in targetIndices)
                {
                    if (!slotDetails.ContainsKey(targetIndex))
                        continue;  // 아티팩트가 없는 슬롯은 무시
                    
                    var detail = slotDetails[targetIndex];
                    var artifact = artifacts[detail.ArtifactId];
                    
                    // 레벨 보정 계산 (IGNORE 효과 처리)
                    if (effect.IsIgnore)
                    {
                        // IGNORE 효과: 제약 무시 플래그 설정 (이미 적용됨)
                        // IGNORE 효과 자체는 점수에 영향 없음
                        continue;
                    }
                    
                    int newLevel = Math.Clamp(detail.ModifiedLevel + effect.Modifier, 0, artifact.MaxLevel);
                    int levelDelta = newLevel - detail.ModifiedLevel;
                    
                    if (levelDelta != 0)
                    {
                        double bonus = GetArtifactEffect(artifact, newLevel) - GetArtifactEffect(artifact, detail.ModifiedLevel);
                        slabBonusScore += bonus;
                        
                        slotDetails[targetIndex] = detail with
                        {
                            ModifiedLevel = newLevel,
                            SlabBonus = detail.SlabBonus + bonus
                        };
                    }
                }
            }
        }
        
        double totalScore = artifactBaseScore + slabBonusScore - constraintPenalty;
        
        return new ScoreBreakdown(
            TotalScore: totalScore,
            ArtifactBaseScore: artifactBaseScore,
            SlabBonusScore: slabBonusScore,
            ConstraintPenalty: constraintPenalty,
            SlotDetails: slotDetails
        );
    }
    
    /// <summary>
    /// 아티팩트 효과 계산 (레벨 기반)
    /// </summary>
    private static double GetArtifactEffect(Artifact artifact, int level)
    {
        // 기본 공식: 레벨 * 베이스점수
        // 추후 아티팩트별 고유 효과로 확장 가능
        return level * BaseScorePerLevel;
    }
    
    /// <summary>
    /// 석판 효과의 대상 슬롯 인덱스들을 반환
    /// </summary>
    private static IEnumerable<int> GetTargetSlotIndices(int slotIdx, SlabEffect effect, InventoryState inventory)
    {
        // 특수 범위 처리 (SlabEffectCoords 사용)
        if (effect.OffsetCol == SlabEffectCoords.AllColumn && effect.OffsetRow == 0)
        {
            // (ALL,0) - 같은 열 전체
            var (col, _) = SlotMath.ToCoord(slotIdx, inventory.Width);
            foreach (var idx in SlotMath.GetColumnIndices(col, inventory.Width, inventory.Height))
                yield return idx;
            yield break;
        }
        
        if (effect.OffsetCol == 0 && effect.OffsetRow == SlabEffectCoords.AllRow)
        {
            // (0,ALL) 또는 (0,ROW_ALL) - 같은 행 전체
            var (_, row) = SlotMath.ToCoord(slotIdx, inventory.Width);
            foreach (var idx in SlotMath.GetRowIndices(row, inventory.Width))
                yield return idx;
            yield break;
        }
        
        if (effect.OffsetCol == SlabEffectCoords.SpecialRowBase)
        {
            // TOP_ROW 또는 BOTTOM_ROW
            if (effect.OffsetRow == 0)
            {
                // 최상단 행 전체
                foreach (var idx in SlotMath.GetRowIndices(0, inventory.Width))
                    yield return idx;
                yield break;
            }
            else if (effect.OffsetRow == 1)
            {
                // 최하단 행 전체
                foreach (var idx in SlotMath.GetRowIndices(inventory.Height - 1, inventory.Width))
                    yield return idx;
                yield break;
            }
        }
        
        if (effect.OffsetCol == SlabEffectCoords.Diagonal)
        {
            // DIAG_LINE_SLASH - 대각선
            foreach (var idx in SlotMath.GetDiagonalSlashIndices(slotIdx, inventory.Width, inventory.Height))
                yield return idx;
            yield break;
        }
        
        // 일반 상대 좌표
        int targetIndex = SlotMath.ApplyOffset(slotIdx, effect.OffsetCol, effect.OffsetRow, inventory.Width, inventory.Height);
        
        if (targetIndex >= 0)
            yield return targetIndex;
    }
}
