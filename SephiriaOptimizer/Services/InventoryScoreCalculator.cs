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
                    
                    // ★ 비활성화된 아티팩트(ModifiedLevel < 0)는 더 이상 효과를 받지 않음
                    if (detail.ModifiedLevel < 0)
                        continue;
                    
                    var artifact = artifacts[detail.ArtifactId];
                    
                    // 레벨 보정 계산 (IGNORE 효과 처리)
                    if (effect.IsIgnore)
                    {
                        // IGNORE 효과: 제약 무시 플래그 설정 (이미 적용됨)
                        // IGNORE 효과 자체는 점수에 영향 없음
                        continue;
                    }
                    
                    // ★ 비활성화 로직: 새 레벨이 0 미만이면 ModifiedLevel을 음수로 설정하여 비활성화 상태로 표시
                    int newLevel = detail.ModifiedLevel + effect.Modifier;
                    
                    // ★ 실제 표시용 레벨 (0 미만은 0으로 클램프, MaxLevel도 적용)
                    int displayLevel = Math.Clamp(newLevel, 0, artifact.MaxLevel);
                    
                    // ★ newLevel과 displayLevel이 다르면 비활성화 발생 (음수) 또는 MaxLevel 초과
                    if (newLevel < 0 || newLevel > artifact.MaxLevel || displayLevel != detail.ModifiedLevel)
                    {
                        double bonus;
                        if (newLevel < 0)
                        {
                            // ★ 비활성화: 기존 점수 전액 삭감 (ModifiedLevel 음수로 설정)
                            bonus = -GetArtifactEffect(artifact, detail.ModifiedLevel);
                        }
                        else
                        {
                            // 일반 레벨 변동
                            bonus = GetArtifactEffect(artifact, displayLevel) - GetArtifactEffect(artifact, detail.ModifiedLevel);
                        }
                        
                        slabBonusScore += bonus;
                        
                        // ★ newLevel이 음수면 그대로 저장 (비활성화 마커), 아니면 displayLevel 저장
                        int finalLevel = newLevel < 0 ? newLevel : displayLevel;
                        
                        slotDetails[targetIndex] = detail with
                        {
                            ModifiedLevel = finalLevel,
                            SlabBonus = detail.SlabBonus + bonus
                        };
                    }
                }
            }
        }
        
        // ★ 최종 점수 계산: 비활성화된(ModifiedLevel < 0) 아티팩트는 점수 0, 제약 페널티도 없음
        double totalScore = 0;
        foreach (var detail in slotDetails.Values)
        {
            if (detail.ModifiedLevel >= 0)
                totalScore += detail.BaseScore + detail.SlabBonus;
            // ModifiedLevel < 0: 비활성화 - 점수 0, 제약 페널티도 없음
        }
        totalScore -= constraintPenalty;  // ★ 비활성화되지 않은 아티팩트의 제약 페널티만 적용
        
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
    /// 석판 효과의 대상 슬롯 인덱스들을 반환 (SlotMath 중앙 메서드 위임, 회전 적용)
    /// </summary>
    private static IEnumerable<int> GetTargetSlotIndices(int slotIdx, SlabEffect effect, InventoryState inventory)
    {
        int rotation = inventory.Slots[slotIdx]?.Rotation ?? 0;
        return SlotMath.GetTargetSlotIndices(slotIdx, effect, inventory.Width, inventory.Height, rotation);
    }
}
