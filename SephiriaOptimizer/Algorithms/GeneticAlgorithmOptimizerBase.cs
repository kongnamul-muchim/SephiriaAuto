using SephiriaOptimizer.Models;
using SephiriaOptimizer.Services;
using SephiriaOptimizer.Utils;

namespace SephiriaOptimizer.Algorithms;

/// <summary>
/// 유전 알고리즘 기반 최적화의 공통 베이스 클래스
/// 핵심: 석판 배치만 최적화, 아티팩트는 버프 슬롯에 자동 배치
/// </summary>
public abstract class GeneticAlgorithmOptimizerBase
{
    protected readonly IScoreCalculator ScoreCalculator;
    protected readonly CachedScoreCalculator CachedCalculator;
    protected readonly InventoryStatePool StatePool = new();

    /// <summary>
    /// Thread-safe Random 인스턴스 (Parallel.For 등 병렬 환경에서도 안전)
    /// </summary>
    private static readonly ThreadLocal<Random> _random = new(() => new Random(Guid.NewGuid().GetHashCode()));
    
    /// <summary>
    /// 현재 스레드에 안전한 Random 인스턴스 반환
    /// </summary>
    protected Random Random => _random.Value!;
    
    // 기본 파라미터
    protected virtual int PopulationSize => 200;
    protected virtual int EliteCount => 20;
    protected virtual double MutationRate => 0.1;
    protected virtual double CrossoverRate => 0.7;
    protected virtual int MaxGenerations => 100;
    protected virtual int StallGenerationLimit => 20;
    
    protected GeneticAlgorithmOptimizerBase(IScoreCalculator scoreCalculator)
    {
        ScoreCalculator = scoreCalculator;
        CachedCalculator = new CachedScoreCalculator(scoreCalculator);
    }
    
    /// <summary>
    /// 최적화 실행 (템플릿 메서드 패턴)
    /// </summary>
    public async Task<OptimizationResult> RunAsync(
        InventoryState initialInventory,
        IReadOnlyList<Artifact> artifacts,
        IReadOnlyList<Slab> slabs,
        List<int> priorityArtifactIds,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default
    )
    {
        var startTime = DateTime.Now;
        int evaluatedCount = 0;
        
        // 1. 초기 집단 생성
        var population = await InitializePopulationAsync(initialInventory, artifacts, slabs, cancellationToken);
        
        // 2. 초기 적합도 평가
        var fitnesses = await EvaluatePopulationAsync(population, artifacts, slabs, priorityArtifactIds, ref evaluatedCount, cancellationToken);
        
        var (bestIndividual, bestScore) = FindBest(population, fitnesses);
        var bestEver = bestIndividual.Clone();
        var bestEverScore = bestScore;
        
        progress?.Report($"초기화 완료. 초기 점수: {bestEverScore:F2}");
        
        int stallCount = 0;
        int generation = 0;
        
        // 3. 진화 루프
        for (generation = 0; generation < MaxGenerations; generation++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            
            // 4. 선택 및 새 세대 생성
            var newPopulation = await CreateNextGenerationAsync(population, fitnesses, artifacts, slabs, priorityArtifactIds, cancellationToken);
            
            // ★ 이전 세대 객체들을 풀에 반납 (GC 부하 감소)
            foreach (var old in population)
            {
                StatePool.Return(old);
            }
            
            population = newPopulation;
            
            // 5. 적합도 평가
            fitnesses = await EvaluatePopulationAsync(population, artifacts, slabs, priorityArtifactIds, ref evaluatedCount, cancellationToken);
            
            // 6. 최고 개체 찾기
            var (genBest, genBestScore) = FindBest(population, fitnesses);
            
            if (genBestScore > bestEverScore)
            {
                bestEver = genBest.Clone();
                bestEverScore = genBestScore;
                stallCount = 0;
                
                progress?.Report($"세대 {generation + 1}: 신규 최고점 {bestEverScore:F2}");
            }
            else
            {
                stallCount++;
            }
            
            // ★ 다양성 체크: 95% 이상이 동일하면 재초기화 (엘리트 보존)
            if (generation > 0 && generation % 5 == 0)
            {
                double diversity = CalculatePopulationDiversity(population);
                if (diversity < 0.05 && stallCount > 5)
                {
                    progress?.Report($"세대 {generation + 1}: 다양성 {diversity:P1}로 조기 수렴 감지 → 재초기화");
                    RestartPopulation(population, artifacts, slabs, bestEver);
                    // stallCount 절반으로 리셋 (완전 리셋 방지)
                    stallCount = Math.Max(1, stallCount / 2);
                }
            }
            
            if (stallCount >= StallGenerationLimit)
            {
                progress?.Report($"{generation + 1} 세대에서 수렴 (점수: {bestEverScore:F2})");
                break;
            }
            
            if ((generation + 1) % 10 == 0)
            {
                progress?.Report($"세대 {generation + 1}: 최고점 {bestEverScore:F2}");
            }
            
            // 취소는 ThrowIfCancellationRequested로 처리되므로 별도 Delay 불필요
        }
        
        var elapsed = DateTime.Now - startTime;
        
        return new OptimizationResult(
            BestState: bestEver,
            BestScore: bestEverScore,
            ElapsedTime: elapsed,
            Generations: generation + 1,
            EvaluatedCount: evaluatedCount
        );
    }
    
    /// <summary>
    /// 초기 집단 생성 (재정의 가능) - ObjectPool 사용 + 그리디 시드 포함
    /// </summary>
    protected virtual Task<List<InventoryState>> InitializePopulationAsync(
        InventoryState template,
        IReadOnlyList<Artifact> artifacts,
        IReadOnlyList<Slab> slabs,
        CancellationToken cancellationToken
    )
    {
        var population = new List<InventoryState>(PopulationSize);
        
        // 첫 번째 개체: 그리디 최적 배치 (좋은 해 근처에서 시작)
        population.Add(CreateGreedyIndividual(template, artifacts, slabs));
        
        // 나머지: 무작위
        for (int i = 1; i < PopulationSize; i++)
        {
            var individual = CreateRandomIndividual(template, artifacts, slabs, new List<int>());
            population.Add(individual);
        }
        
        return Task.FromResult(population);
    }
    
    /// <summary>
    /// 그리디 최적 개체 생성 - 석판을 최적 위치에 배치하고 아티팩트는 버프 순으로 배치
    /// </summary>
    protected InventoryState CreateGreedyIndividual(
        InventoryState template,
        IReadOnlyList<Artifact> artifacts,
        IReadOnlyList<Slab> slabs)
    {
        var individual = StatePool.Get(template.Width, template.Height);
        
        var allItems = new List<InventoryItem>();
        for (int i = 0; i < template.Slots.Length; i++)
        {
            var item = template.Slots[i];
            if (item != null && item.Type != ItemType.None)
            {
                allItems.Add(item);
            }
        }
        
        var artifacts2Place = allItems.Where(i => i.Type == ItemType.Artifact).ToList();
        var slabs2Place = allItems.Where(i => i.Type == ItemType.Slab).ToList();
        
        var availableSlots = Enumerable.Range(0, individual.Slots.Length).ToList();
        
        // 1. 석판을 활성화 조건에 맞게 최적 위치에 배치
        foreach (var slabItem in slabs2Place)
        {
            if (slabItem.DataId < 0 || slabItem.DataId >= slabs.Count)
                continue;
            
            var slabData = slabs[slabItem.DataId];
            int bestSlot = -1;
            
            if (slabData.HasActivationCondition)
            {
                // 활성화 조건을 만족하는 슬롯 중 첫 번째 선택
                var validSlots = availableSlots.Where(slot =>
                {
                    foreach (var cond in slabData.ActivationConditions)
                    {
                        bool valid = cond.Type switch
                        {
                            ActivationConditionType.TopRow => SlotMath.IsTopRow(slot, individual.Width),
                            ActivationConditionType.BottomRow => SlotMath.IsBottomRow(slot, individual.Width, individual.Height),
                            ActivationConditionType.LeftColumn => SlotMath.IsLeftColumn(slot, individual.Width),
                            ActivationConditionType.RightColumn => SlotMath.IsRightColumn(slot, individual.Width, individual.Height),
                            _ => true
                        };
                        if (!valid) return false;
                    }
                    return true;
                }).ToList();
                
                if (validSlots.Count > 0)
                    bestSlot = validSlots[0];  // 첫 번째 유효한 슬롯
            }
            
            if (bestSlot < 0 && availableSlots.Count > 0)
                bestSlot = availableSlots[0];  // 첫 번째 빈 슬롯
            
            if (bestSlot >= 0)
            {
                individual.SetItem(bestSlot, new InventoryItem(ItemType.Slab, slabItem.DataId, 0, 0));
                availableSlots.Remove(bestSlot);
            }
        }
        
        // 2. 아티팩트를 버프 순으로 자동 배치
        var priorityIds = new List<int>();
        FillArtifactsByBuff(individual, artifacts2Place, artifacts, slabs, availableSlots, priorityIds);
        
        return individual;
    }
    
    /// <summary>
    /// 다음 세대 생성 (재정의 가능)
    /// </summary>
    protected virtual Task<List<InventoryState>> CreateNextGenerationAsync(
        List<InventoryState> population,
        double[] fitnesses,
        IReadOnlyList<Artifact> artifacts,
        IReadOnlyList<Slab> slabs,
        List<int> priorityArtifactIds,
        CancellationToken cancellationToken
    )
    {
        var newPopulation = new List<InventoryState>();
        
        // 엘리트 보존
        var eliteIndices = GetEliteIndices(fitnesses, EliteCount);
        foreach (var idx in eliteIndices)
        {
            newPopulation.Add(population[idx].Clone());
        }
        
        // 교차 및 변이
        while (newPopulation.Count < PopulationSize)
        {
            var parent1 = TournamentSelect(population, fitnesses);
            var parent2 = TournamentSelect(population, fitnesses);
            
            InventoryState child;
            
            if (Random.NextDouble() < CrossoverRate)
            {
                child = Crossover(parent1, parent2, artifacts, slabs);
            }
            else
            {
                child = Random.Next(2) == 0 ? parent1.Clone() : parent2.Clone();
            }
            
            if (Random.NextDouble() < MutationRate)
            {
                Mutate(child, artifacts, slabs);
            }
            
            newPopulation.Add(child);
        }
        
        return Task.FromResult(newPopulation);
    }
    
    /// <summary>
    /// 적합도 평가 (재정의 가능) - 병렬 처리 + 캐싱
    /// </summary>
    protected virtual Task<double[]> EvaluatePopulationAsync(
        List<InventoryState> population,
        IReadOnlyList<Artifact> artifacts,
        IReadOnlyList<Slab> slabs,
        List<int> priorityArtifactIds,
        ref int evaluatedCount,
        CancellationToken cancellationToken
    )
    {
        var fitnesses = new double[population.Count];
        
        // 세대 전환마다 캐시 초기화 (이전 세대와 중복 적은 점 고려)
        CachedCalculator.ResetCache();
        
        Parallel.For(0, population.Count, new ParallelOptions 
        { 
            CancellationToken = cancellationToken,
            MaxDegreeOfParallelism = Environment.ProcessorCount
        }, i =>
        {
            fitnesses[i] = CachedCalculator.Calculate(population[i], artifacts, slabs);
        });
        
        evaluatedCount += population.Count;
        
        return Task.FromResult(fitnesses);
    }
    
    /// <summary>
    /// 무작위 개체 생성 (석판 배치만 최적화, 아티팩트는 자동 배치)
    /// </summary>
    /// <param name="template">템플릿 인벤토리</param>
    /// <param name="artifacts">아티펙트 정의</param>
    /// <param name="slabs">석판 정의</param>
    /// <param name="priorityArtifactIds">우선 강화 아티펙트 ID 목록</param>
    protected InventoryState CreateRandomIndividual(
        InventoryState template,
        IReadOnlyList<Artifact> artifacts,
        IReadOnlyList<Slab> slabs,
        List<int> priorityArtifactIds)
    {
        var individual = StatePool.Get(template.Width, template.Height);
        
        // 현재 인벤토리에서 아이템 추출
        var allItems = new List<InventoryItem>();
        for (int i = 0; i < template.Slots.Length; i++)
        {
            var item = template.Slots[i];
            if (item != null && item.Type != ItemType.None)
            {
                allItems.Add(item);
            }
        }
        
        // 아티팩트와 석판 분리 (★ 우선 강화 아티펙트는 나중에 별도 처리)
        var artifacts2Place = allItems.Where(i => i.Type == ItemType.Artifact).ToList();
        var slabs2Place = allItems.Where(i => i.Type == ItemType.Slab).ToList();
        
        // ★ 우선 강화 아티펙트 분리 (배치 순서 결정용)
        var priorityArtifactIdsInItems = priorityArtifactIds.Count > 0
            ? artifacts2Place.Where(a => priorityArtifactIds.Contains(a.DataId)).ToList()
            : new List<InventoryItem>();
        
        // ★ 우선 강화 아티펙트를 맨 앞으로, 나머지는 레벨 순
        var sortedArtifacts = artifacts2Place
            .OrderByDescending(a => priorityArtifactIds.Contains(a.DataId))  // ★ 우선
            .ThenByDescending(a => a.BaseLevel)  // 레벨 높은 순
            .ToList();
        
        var availableSlots = Enumerable.Range(0, individual.Slots.Length).ToList();
        
        // 1. 석판 먼저 배치 (활성화 조건 고려 + ★ 아티펙트 기준)
        // ★ 아티펙트가 있으면 해당 아티펙트의 최대레벨을 기준으로 석판 배치
        var priorityArtifacts = priorityArtifactIds.Count > 0 
            ? artifacts2Place.Where(a => priorityArtifactIds.Contains(a.DataId)).ToList()
            : null;
        
        // ★ 아티펙트가 있으면 그 중 가장 높은 최대레벨을 기준으로 버프 계산
        int priorityMaxLevel = 0;
        if (priorityArtifacts != null && priorityArtifacts.Count > 0)
        {
            priorityMaxLevel = priorityArtifacts.Max(a => 
            {
                if (a.DataId >= 0 && a.DataId < artifacts.Count)
                    return artifacts[a.DataId].MaxLevel;
                return a.BaseLevel;
            });
        }
        
        // 석판 배치 (★ 아티펙트 기준 버프 계산)
        foreach (var slabItem in slabs2Place)
        {
            if (slabItem.DataId < 0 || slabItem.DataId >= slabs.Count)
                continue;
            
            var slabData = slabs[slabItem.DataId];
            int bestSlot = -1;
            
            // 활성화 조건이 있으면 조건에 맞는 슬롯 찾기
            if (slabData.HasActivationCondition)
            {
                var validSlots = availableSlots.Where(slot => 
                {
                    foreach (var cond in slabData.ActivationConditions)
                    {
                        bool valid = cond.Type switch
                        {
                            ActivationConditionType.TopRow => SlotMath.IsTopRow(slot, individual.Width),
                            ActivationConditionType.BottomRow => SlotMath.IsBottomRow(slot, individual.Width, individual.Height),
                            ActivationConditionType.LeftColumn => SlotMath.IsLeftColumn(slot, individual.Width),
                            ActivationConditionType.RightColumn => SlotMath.IsRightColumn(slot, individual.Width, individual.Height),
                            _ => true
                        };
                        if (!valid) return false;
                    }
                    return true;
                }).ToList();
                
                if (validSlots.Count > 0)
                {
                    bestSlot = validSlots[Random.Next(validSlots.Count)];
                }
            }
            
            // 활성화 조건이 없거나 조건에 맞는 슬롯이 없으면 무작위
            if (bestSlot < 0 && availableSlots.Count > 0)
            {
                bestSlot = availableSlots[Random.Next(availableSlots.Count)];
            }
            
            if (bestSlot >= 0)
            {
                int rotation = slabData.Rotatable ? Random.Next(4) : 0;  // 회전 불가 석판은 항상 0
                individual.SetItem(bestSlot, new InventoryItem(
                    ItemType.Slab, 
                    slabItem.DataId, 
                    0, 
                    rotation
                ));
                availableSlots.Remove(bestSlot);
            }
        }
        
        // 2. 아티팩트 자동 배치 (버프 슬롯 우선, ★ 우선 강화 아티펙트 먼저)
        FillArtifactsByBuff(individual, sortedArtifacts, artifacts, slabs, availableSlots, priorityArtifactIds);
        
        return individual;
    }
    
    /// <summary>
    /// 아티팩트를 버프 슬롯에 우선 배치 (★ 우선 강화 아티펙트 먼저)
    /// </summary>
    /// <param name="individual">인벤토리 상태</param>
    /// <param name="artifacts2Place">배치할 아티팩트 리스트</param>
    /// <param name="artifactDefs">아티펙트 정의</param>
    /// <param name="slabs">석판 정의</param>
    /// <param name="availableSlots">사용 가능한 슬롯</param>
    /// <param name="priorityArtifactIds">우선 강화 아티펙트 ID 목록</param>
    /// <returns>IGNORE 석판이 있고 제약 아티펙트가 없는 경우 true</returns>
    protected bool FillArtifactsByBuff(
        InventoryState individual,
        List<InventoryItem> artifacts2Place,
        IReadOnlyList<Artifact> artifactDefs,
        IReadOnlyList<Slab> slabs,
        List<int> availableSlots,
        List<int> priorityArtifactIds)
    {
        // 0. 버프 맵 계산 (먼저 계산)
        var allSlots = availableSlots.ToList();
        var buffMap = new Dictionary<int, int>();
        foreach (var slot in allSlots)
        {
            buffMap[slot] = 0;
        }
        
        // IGNORE 범위 추적 및 버프 계산
        var ignoreSlots = new HashSet<int>();
        
        foreach (var slabIndex in individual.SlabSlotIndices)
        {
            var slabItem = individual.Slots[slabIndex];
            if (slabItem == null) continue;
            var slabData = slabs[slabItem.DataId];
            
            if (!individual.CheckSlabActivation(slabIndex, slabData))
                continue;
            
            foreach (var effect in slabData.EffectMap)
            {
                int rotation = individual.Slots[slabIndex]?.Rotation ?? 0;
                
                if (effect.IsIgnore)
                {
                    var targetIndices = SlotMath.GetTargetSlotIndices(slabIndex, effect, individual.Width, individual.Height, rotation);
                    foreach (var targetIndex in targetIndices)
                    {
                        if (allSlots.Contains(targetIndex))
                            ignoreSlots.Add(targetIndex);
                    }
                    continue;
                }
                
                // ★ 음수 효과도 버프 맵에 포함 (레벨 감소 위치 회피)
                var targetIndices2 = SlotMath.GetTargetSlotIndices(slabIndex, effect, individual.Width, individual.Height, rotation);
                foreach (var targetIndex in targetIndices2)
                {
                    if (buffMap.ContainsKey(targetIndex))
                    {
                        buffMap[targetIndex] += effect.Modifier;
                    }
                }
            }
        }
        
        // 특수 아티펙트 배치: 하얀종이 -> 차가운 자물쇠 -> 캘세더니 열쇠
        var remainingSlots = allSlots.ToList();
        
        // ★ 배치 완료된 특수 아티펙트들을 artifacts2Place에서 제거하기 위해 추적
        var placedSpecialItems = new List<InventoryItem>();
        
        // 2-1. 하얀 종이 배치 (양옆에 설정 콤보가 있는 슬롯 우선)
        foreach (var item in artifacts2Place.Where(i => 
            i.DataId >= 0 && i.DataId < artifactDefs.Count && artifactDefs[i.DataId].IsWhitePaper))
        {
            var userCombo = item.UserCombo; // 사용자 설정 콤보
            
            // 양옆이 설정 콤보와 같은 슬롯 찾기
            var validSlots = remainingSlots.Where(slot =>
            {
                if (string.IsNullOrEmpty(userCombo)) return false;
                
                // 좌우 슬롯 확인
                var (col, _) = SlotMath.ToCoord(slot, individual.Width);
                
                // 왼쪽 슬롯
                int leftSlot = col > 0 ? slot - 1 : -1;
                // 오른쪽 슬롯
                int rightSlot = col < individual.Width - 1 ? slot + 1 : -1;
                
                string? leftCombo = null;
                string? rightCombo = null;
                
                if (leftSlot >= 0 && leftSlot < individual.Slots.Length)
                {
                    var leftItem = individual.GetItem(leftSlot);
                    if (leftItem?.IsArtifact == true && leftItem.DataId >= 0 && leftItem.DataId < artifactDefs.Count)
                    {
                        leftCombo = leftItem.UserCombo ?? artifactDefs[leftItem.DataId].Combo?.FirstOrDefault();
                    }
                }
                
                if (rightSlot >= 0 && rightSlot < individual.Slots.Length)
                {
                    var rightItem = individual.GetItem(rightSlot);
                    if (rightItem?.IsArtifact == true && rightItem.DataId >= 0 && rightItem.DataId < artifactDefs.Count)
                    {
                        rightCombo = rightItem.UserCombo ?? artifactDefs[rightItem.DataId].Combo?.FirstOrDefault();
                    }
                }
                
                // 양쪽 모두 설정 콤보와 같아야 함
                return leftCombo == userCombo && rightCombo == userCombo;
            }).ToList();
            
            if (validSlots.Count > 0)
            {
                var bestSlot = validSlots.OrderByDescending(s => buffMap.GetValueOrDefault(s, 0)).First();
                individual.SetItem(bestSlot, item);
                remainingSlots.Remove(bestSlot);
                placedSpecialItems.Add(item);  // ★ 배치 완료 추적
            }
            else if (remainingSlots.Count > 0)
            {
                // 조건을 만족하는 슬롯이 없으면 가장 높은 버프 가진 곳에 배치
                var bestSlot = remainingSlots.OrderByDescending(s => buffMap.GetValueOrDefault(s, 0)).First();
                individual.SetItem(bestSlot, item);
                remainingSlots.Remove(bestSlot);
                placedSpecialItems.Add(item);  // ★ 배치 완료 추적
            }
        }
        
        // 1-2. 차가운 자물쇠 배치 (양옆이 비어있어야 함)
        foreach (var item in artifacts2Place.Where(i => 
            i.DataId >= 0 && i.DataId < artifactDefs.Count && artifactDefs[i.DataId].IsColdLock))
        {
            // 양옆이 비어있는 슬롯 찾기
            var validSlots = remainingSlots.Where(slot => 
                SlotMath.AreBothAdjacentEmpty(slot, individual.Width, individual.Height, individual.Slots)).ToList();
            
            if (validSlots.Count > 0)
            {
                var bestSlot = validSlots.OrderByDescending(s => buffMap.GetValueOrDefault(s, 0)).First();
                individual.SetItem(bestSlot, item);
                remainingSlots.Remove(bestSlot);
                placedSpecialItems.Add(item);  // ★ 배치 완료 추적
                
                // 차가운 자물쇠의 양옆 슬롯을 사용 불가로마크
                var (col, _) = SlotMath.ToCoord(bestSlot, individual.Width);
                int leftSlot = col > 0 ? bestSlot - 1 : -1;
                int rightSlot = col < individual.Width - 1 ? bestSlot + 1 : -1;
                if (leftSlot >= 0) remainingSlots.Remove(leftSlot);
                if (rightSlot >= 0) remainingSlots.Remove(rightSlot);
            }
            else if (remainingSlots.Count > 0)
            {
                // 조건을 만족하는 슬롯이 없으면 가장 높은 버프 가진 곳에 배치
                var bestSlot = remainingSlots.OrderByDescending(s => buffMap.GetValueOrDefault(s, 0)).First();
                individual.SetItem(bestSlot, item);
                remainingSlots.Remove(bestSlot);
                placedSpecialItems.Add(item);  // ★ 배치 완료 추적
            }
        }
        
        // 1-3. 캘세더니 열쇠 배치 (★ 절대값 행 설정을 반드시 준수)
        foreach (var item in artifacts2Place.Where(i => 
            i.DataId >= 0 && i.DataId < artifactDefs.Count && artifactDefs[i.DataId].IsCaldrayKey))
        {
            var userCombo = item.UserCombo; // 사용자 설정 콤보 (행 번호로 사용)
            
            // 행 번호 파싱 (사용자 콤보가 행 번호)
            int targetRow = -1;
            if (!string.IsNullOrEmpty(userCombo) && int.TryParse(userCombo, out int row))
            {
                targetRow = row - 1; // 1행 -> index 0
            }
            else
            {
                // ★ 행 번호가 없으면 절대값 설정 없음 - 배치 안함 (이후 로직에서 처리하지 않음)
                continue;
            }
            
            // ★ 설정된 행에 있는 슬롯만 (절대값 강제)
            var validSlots = remainingSlots.Where(slot =>
            {
                var (_, row) = SlotMath.ToCoord(slot, individual.Width);
                return row == targetRow;
            }).ToList();
            
            // ★ 조건을 만족하는 슬롯이 있을 때만 배치 (절대값 무시 불가)
            if (validSlots.Count > 0)
            {
                var bestSlot = validSlots.OrderByDescending(s => buffMap.GetValueOrDefault(s, 0)).First();
                // ★ IsFixed = true로 설정하여 재배치 방지
                individual.SetItem(bestSlot, item with { IsFixed = true });
                remainingSlots.Remove(bestSlot);
                placedSpecialItems.Add(item);  // ★ 배치 완료 추적
            }
            else
            {
                // ★ 해당 행에 빈 슬롯 없음 - 배치하지 않음 (절대값 설정 유지)
            }
        }
        
// ★ 배치 완료된 특수 아티펙트들을 artifacts2Place에서 제거
        foreach (var placedItem in placedSpecialItems)
        {
            artifacts2Place.Remove(placedItem);
        }
        
        // 3. IGNORE 로직 결정 및 배치 (기존 로직)
        
        foreach (var slabIndex in individual.SlabSlotIndices)
        {
            var slabItem = individual.Slots[slabIndex];
            if (slabItem == null) continue;
            var slabData = slabs[slabItem.DataId];
            
            // 활성화 조건 확인
            if (!individual.CheckSlabActivation(slabIndex, slabData))
                continue;
            
            foreach (var effect in slabData.EffectMap)
            {
                int rotation = individual.Slots[slabIndex]?.Rotation ?? 0;
                
                // IGNORE 효과 추적
                if (effect.IsIgnore)
                {
                    var targetIndices = SlotMath.GetTargetSlotIndices(slabIndex, effect, individual.Width, individual.Height, rotation);
                    foreach (var targetIndex in targetIndices)
                    {
                        if (remainingSlots.Contains(targetIndex))
                            ignoreSlots.Add(targetIndex);
                    }
                    continue;
                }
                
                // ★ 음수 효과도 버프 맵에 포함 (레벨 감소 위치 회피)
                var targetIndices2 = SlotMath.GetTargetSlotIndices(slabIndex, effect, individual.Width, individual.Height, rotation);
                foreach (var targetIndex in targetIndices2)
                {
                    if (buffMap.ContainsKey(targetIndex))
                    {
                        buffMap[targetIndex] += effect.Modifier;
                    }
                }
            }
        }
        
        // 2. ★ 배치된 특수 아티팩트 제외 후, 아티팩트를 BaseLevel 내림차순으로 정렬
        var sortedArtifacts = artifacts2Place
            .Where(a => !placedSpecialItems.Contains(a))  // ★ 배치된 특수 아티팩트 제외
            .OrderByDescending(a => a.BaseLevel)
            .ToList();
        
        // 3. 아티펙트 분류: 하얀종이 -> 자물쇠 -> 열쇠 -> 우선강화 -> 제약 -> 일반
        var whitePaperArtifacts = new List<(InventoryItem item, Artifact artifactDef)>();  // 하얀 종이
        var coldLockArtifacts = new List<(InventoryItem item, Artifact artifactDef)>();    // 차가운 자물쇠
        var caldrayKeyArtifacts = new List<(InventoryItem item, Artifact artifactDef)>();  // 캘세더니 열쇠
        var priorityArtifacts = new List<(InventoryItem item, Artifact artifactDef)>();    // 우선 강화
        var constrainedArtifacts = new List<(InventoryItem item, Artifact artifactDef)>(); // 제약
        var normalArtifacts = new List<(InventoryItem item, Artifact artifactDef)>();     // 일반
        
        foreach (var item in sortedArtifacts)
        {
            if (item.DataId >= 0 && item.DataId < artifactDefs.Count)
            {
                var artifactDef = artifactDefs[item.DataId];
                
                // 순서: 하얀종이 > 자물쇠 > 열쇠 > 우선강화 > 제약 > 일반
                if (artifactDef.IsWhitePaper)
                    whitePaperArtifacts.Add((item, artifactDef));
                else if (artifactDef.IsColdLock)
                    coldLockArtifacts.Add((item, artifactDef));
                else if (artifactDef.IsCaldrayKey)
                    caldrayKeyArtifacts.Add((item, artifactDef));
                else if (priorityArtifactIds.Contains(item.DataId))
                    priorityArtifacts.Add((item, artifactDef));
                else if (artifactDef.HasConstraint)
                    constrainedArtifacts.Add((item, artifactDef));
                else
                    normalArtifacts.Add((item, artifactDef));
            }
            else
            {
                normalArtifacts.Add((item, null!));
            }
        }
        
        // 4. IGNORE 로직에 따라 아티펙트 배치 (3개 분기를 하나로 통합)
        bool hasIgnoreSlab = ignoreSlots.Count > 0;
        bool needAskUser = hasIgnoreSlab && constrainedArtifacts.Count == 0;
        
        // 사용 가능한 슬롯 준비
        var remainingSlots4 = availableSlots.ToList();
        
        // 제약 아티펙트 배치
        PlaceConstrainedArtifacts(individual, constrainedArtifacts, ignoreSlots, buffMap, remainingSlots4);
        
        // 남은 슬롯을 버프 순으로 정렬하여 우선 강화 → 일반 순서로 배치
        var buffSlots4 = remainingSlots4.OrderByDescending(s => buffMap.GetValueOrDefault(s, 0)).ToList();
        
        PlaceArtifactList(individual, priorityArtifacts, buffSlots4, remainingSlots4);
        PlaceArtifactList(individual, normalArtifacts, buffSlots4, remainingSlots4);
        PlaceArtifactList(individual, constrainedArtifacts, buffSlots4, remainingSlots4);
        
        return needAskUser;
    }
    
    /// <summary>
    /// 제약 조건이 있는 아티팩트를 배치합니다.
    /// IGNORE 범위가 있으면 해당 범위 내에서 제약 조건을 우선 만족시키고,
    /// 없으면 일반 슬롯 중 제약 조건을 만족하는 곳에 배치합니다.
    /// </summary>
    private static void PlaceConstrainedArtifacts(
        InventoryState individual,
        List<(InventoryItem item, Artifact artifactDef)> constrainedArtifacts,
        HashSet<int> ignoreSlots,
        Dictionary<int, int> buffMap,
        List<int> remainingSlots)
    {
        foreach (var (item, artifactDef) in constrainedArtifacts)
        {
            if (artifactDef == null || !artifactDef.HasConstraint) continue;
            
            // IGNORE 범위가 있으면 해당 범위 내에서 먼저 시도
            List<int> candidates;
            if (ignoreSlots.Count > 0)
            {
                candidates = remainingSlots
                    .Where(s => ignoreSlots.Contains(s) && individual.CheckArtifactConstraint(s, artifactDef))
                    .OrderByDescending(s => buffMap.GetValueOrDefault(s, 0))
                    .ToList();
                
                if (candidates.Count > 0)
                {
                    individual.SetItem(candidates[0], item);
                    remainingSlots.Remove(candidates[0]);
                    continue;
                }
            }
            
            // IGNORE 범위 밖 또는 IGNORE가 없는 경우 일반 제약 조건 검사
            candidates = remainingSlots
                .Where(s => individual.CheckArtifactConstraint(s, artifactDef))
                .OrderByDescending(s => buffMap.GetValueOrDefault(s, 0))
                .ToList();
            
            if (candidates.Count > 0)
            {
                individual.SetItem(candidates[0], item);
                remainingSlots.Remove(candidates[0]);
            }
        }
    }
    
    /// <summary>
    /// 주어진 아티펙트 목록을 버프 순으로 정렬된 슬롯에 순차 배치합니다.
    /// </summary>
    private static void PlaceArtifactList(
        InventoryState individual,
        List<(InventoryItem item, Artifact artifactDef)> artifacts,
        List<int> buffSortedSlots,
        List<int> remainingSlots)
    {
        foreach (var (item, _) in artifacts)
        {
            if (buffSortedSlots.Count == 0) break;
            
            // 이미 배치된 동일 아티팩트가 있는지 확인 (중복 방지)
            if (individual.Slots.Any(s => s?.DataId == item.DataId && s?.Type == ItemType.Artifact))
                continue;
            
            var slot = buffSortedSlots[0];
            buffSortedSlots.RemoveAt(0);
            
            individual.SetItem(slot, item);
            remainingSlots.Remove(slot);
        }
    }
    
    /// <summary>
    /// 최고 개체 찾기
    /// </summary>
    protected (InventoryState individual, double score) FindBest(List<InventoryState> population, double[] fitnesses)
    {
        int bestIndex = 0;
        double bestScore = fitnesses[0];
        
        for (int i = 1; i < population.Count; i++)
        {
            if (fitnesses[i] > bestScore)
            {
                bestScore = fitnesses[i];
                bestIndex = i;
            }
        }
        
        return (population[bestIndex], bestScore);
    }
    
    /// <summary>
    /// 집단 다양성 측정 (0~1, 1 = 완전 다양, 0 = 전부 동일)
    /// 각 슬롯의 구성을 비교하여 서로 다른 개체 쌍의 비율 계산
    /// </summary>
    protected double CalculatePopulationDiversity(List<InventoryState> population)
    {
        if (population.Count <= 1) return 1.0;
        
        int totalPairs = 0;
        int diffPairs = 0;
        int sampleSize = Math.Min(population.Count, 20);  // 성능을 위해 최대 20개만 비교
        
        for (int i = 0; i < sampleSize; i++)
        {
            for (int j = i + 1; j < sampleSize; j++)
            {
                if (!StatesAreEqual(population[i], population[j]))
                    diffPairs++;
                totalPairs++;
            }
        }
        
        return totalPairs > 0 ? (double)diffPairs / totalPairs : 0;
    }
    
    /// <summary>
    /// 두 InventoryState가 동일한 구성인지 비교
    /// </summary>
    private static bool StatesAreEqual(InventoryState a, InventoryState b)
    {
        if (a.Slots.Length != b.Slots.Length)
            return false;
        
        for (int i = 0; i < a.Slots.Length; i++)
        {
            var slotA = a.Slots[i];
            var slotB = b.Slots[i];
            
            if (slotA == null && slotB == null) continue;
            if (slotA == null || slotB == null) return false;
            if (slotA.Type != slotB.Type) return false;
            if (slotA.Type != ItemType.None)
            {
                if (slotA.DataId != slotB.DataId) return false;
                if (slotA.Rotation != slotB.Rotation) return false;
            }
        }
        
        return true;
    }
    
    /// <summary>
    /// 조기 수렴 시 집단 재초기화 (최고 개체는 보존)
    /// </summary>
    protected void RestartPopulation(
        List<InventoryState> population,
        IReadOnlyList<Artifact> artifacts,
        IReadOnlyList<Slab> slabs,
        InventoryState bestEver)
    {
        // 최고 개체 보존
        var bestClone = bestEver.Clone();
        
        // 기존 개체들을 풀에 반납
        foreach (var ind in population)
        {
            StatePool.Return(ind);
        }
        population.Clear();
        
        // 첫 번째: 최고 개체
        population.Add(bestClone);
        
        // 나머지: 무작위 재생성
        for (int i = 1; i < PopulationSize; i++)
        {
            population.Add(CreateRandomIndividual(bestEver, artifacts, slabs, new List<int>()));
        }
    }
    
    /// <summary>
    /// 엘리트 선택
    /// </summary>
    protected List<int> GetEliteIndices(double[] fitnesses, int count)
    {
        return fitnesses
            .Select((f, i) => (Index: i, Fitness: f))
            .OrderByDescending(x => x.Fitness)
            .Take(count)
            .Select(x => x.Index)
            .ToList();
    }
    
    /// <summary>
    /// 토너먼트 선택
    /// </summary>
    protected InventoryState TournamentSelect(List<InventoryState> population, double[] fitnesses)
    {
        var indices = Enumerable.Range(0, population.Count).OrderBy(_ => Random.Next()).Take(3).ToList();
        var bestIndex = indices.OrderByDescending(i => fitnesses[i]).First();
        return population[bestIndex];
    }
    
    /// <summary>
    /// 교차 연산 (석판 위치만 조합, 아티팩트는 자동 재배치)
    /// 핵심: 부모 중 한 쪽의 석판 구성을 기준으로, 일부 위치만 교환
    /// </summary>
    protected virtual InventoryState Crossover(InventoryState parent1, InventoryState parent2, IReadOnlyList<Artifact> artifacts, IReadOnlyList<Slab> slabs)
    {
        var child = StatePool.Get(parent1.Width, parent1.Height);
        
        // 부모에서 석판 추출 (DataId 기준으로 매칭)
        var parent1Slabs = new List<(int SlotIndex, InventoryItem Item)>();
        var parent2Slabs = new List<(int SlotIndex, InventoryItem Item)>();
        
        for (int i = 0; i < parent1.Slots.Length; i++)
        {
            if (parent1.Slots[i]?.IsSlab == true)
                parent1Slabs.Add((i, parent1.Slots[i]!));
            if (parent2.Slots[i]?.IsSlab == true)
                parent2Slabs.Add((i, parent2.Slots[i]!));
        }
        
        // 부모에서 아티팩트 추출 (재배치용) - parent1 기준
        // ★ IsFixed = true인 아티팩트는 그대로 child에 배치 (절대값 위치 유지)
        var artifactsToPlace = new List<InventoryItem>();
        var usedSlotsForFixed = new HashSet<int>();
        
        for (int i = 0; i < parent1.Slots.Length; i++)
        {
            if (parent1.Slots[i]?.IsArtifact == true)
            {
                var artifactItem = parent1.Slots[i]!;
                
                // ★ 고정된 아티팩트는 그대로 child에 배치
                if (artifactItem.IsFixed)
                {
                    child.SetItem(i, artifactItem);
                    usedSlotsForFixed.Add(i);
                }
                else
                {
                    artifactsToPlace.Add(artifactItem);
                }
            }
        }
        
        var availableSlots = Enumerable.Range(0, child.Slots.Length)
            .Where(s => !usedSlotsForFixed.Contains(s))
            .ToList();
        
        // 석판 교차: parent1의 석판 목록을 기준으로, 각 석판의 위치를 parent1 또는 parent2에서 선택
        // 1. parent1의 각 석판에 대해: 50% 확률로 parent1 위치, 50%로 parent2에서 같은 DataId 석판 위치
        var childSlabs = new List<InventoryItem>();
        var usedSlots = new HashSet<int>(usedSlotsForFixed);  // ★ 고정된 아티팩트 슬롯 포함
        
        foreach (var (slot1, item1) in parent1Slabs)
        {
            int chosenSlot = slot1; // 기본: parent1 위치
            
            // parent2에서 같은 DataId의 석판 찾기
            var matchingP2 = parent2Slabs.FirstOrDefault(s => s.Item.DataId == item1.DataId);
            if (matchingP2 != default && Random.NextDouble() < 0.5)
            {
                chosenSlot = matchingP2.SlotIndex;
            }
            
            // 중복 슬롯 방지
            if (usedSlots.Contains(chosenSlot))
            {
                // 이미 사용 중인 슬롯이면 빈 슬롯에 배치
                var freeSlots = availableSlots.Where(s => !usedSlots.Contains(s)).ToList();
                if (freeSlots.Count > 0)
                {
                    chosenSlot = freeSlots[Random.Next(freeSlots.Count)];
                }
                else
                {
                    continue; // 배치할 곳 없음
                }
            }
            
            // ★ 회전 불가 석판은 회전값 0으로 강제
            var placedItem = (item1.DataId >= 0 && item1.DataId < slabs.Count && !slabs[item1.DataId].Rotatable)
                ? item1 with { Rotation = 0 }
                : item1;
            child.SetItem(chosenSlot, placedItem);
            usedSlots.Add(chosenSlot);
            availableSlots.Remove(chosenSlot);
            childSlabs.Add(placedItem);
        }
        
        // 아티팩트 자동 재배치 (버프 슬롯 우선)
        FillArtifactsByBuff(child, artifactsToPlace, artifacts, slabs, availableSlots, new List<int>());
        
        return child;
    }
    
    /// <summary>
    /// 변이 연산 (석판 위치만 변경, 아티팩트는 자동 재배치)
    /// </summary>
    protected virtual void Mutate(InventoryState individual, IReadOnlyList<Artifact> artifacts, IReadOnlyList<Slab> slabs)
    {
        // 석판 위치/회 변경
        var slabIndices = individual.SlabSlotIndices.ToList();
        foreach (var slabIndex in slabIndices)
        {
            if (Random.NextDouble() < 0.5)
            {
                var slabInventoryItem = individual.Slots[slabIndex];
                if (slabInventoryItem == null) continue;
                
                var slabData = slabs[slabInventoryItem.DataId];
                var emptySlots = individual.GetEmptySlotIndices().ToList();
                
                // 회전 변경 (30% 확률)
                if (slabData.Rotatable && Random.NextDouble() < 0.3)
                {
                    var newRotation = (slabInventoryItem.Rotation + Random.Next(1, 4)) % 4;
                    individual.SetItem(slabIndex, slabInventoryItem with { Rotation = newRotation });
                }
                
                // 활성화 조건이 있는 석판 위치 변경
                if (slabData.HasActivationCondition && emptySlots.Count > 0)
                {
                    bool currentlyActive = individual.CheckSlabActivation(slabIndex, slabData);
                    
                    if (!currentlyActive || Random.NextDouble() < 0.2)
                    {
                        var validSlots = emptySlots.Where(slot =>
                        {
                            foreach (var cond in slabData.ActivationConditions)
                            {
                                bool valid = cond.Type switch
                                {
                                    ActivationConditionType.TopRow => SlotMath.IsTopRow(slot, individual.Width),
                                    ActivationConditionType.BottomRow => SlotMath.IsBottomRow(slot, individual.Width, individual.Height),
                                    ActivationConditionType.LeftColumn => SlotMath.IsLeftColumn(slot, individual.Width),
                                    ActivationConditionType.RightColumn => SlotMath.IsRightColumn(slot, individual.Width, individual.Height),
                                    _ => true
                                };
                                if (!valid) return false;
                            }
                            return true;
                        }).ToList();
                        
                        if (validSlots.Count > 0)
                        {
                            var newSlot = validSlots[Random.Next(validSlots.Count)];
                            individual.ClearSlot(slabIndex);
                            individual.SetItem(newSlot, slabInventoryItem);
                        }
                    }
                }
            }
        }
        
        // 3. 두 석판 위치 스왑 (5% 확률) - 다양성 증가
        if (slabIndices.Count >= 2 && Random.NextDouble() < 0.05)
        {
            var idx1 = slabIndices[Random.Next(slabIndices.Count)];
            var idx2 = slabIndices[Random.Next(slabIndices.Count)];
            if (idx1 != idx2)
            {
                var item1 = individual.Slots[idx1];
                var item2 = individual.Slots[idx2];
                if (item1?.IsSlab == true && item2?.IsSlab == true)
                {
                    individual.SetItem(idx1, item2);
                    individual.SetItem(idx2, item1);
                }
            }
        }
        
        // 아티팩트 재배치 (변경된 석판 위치에 맞춰 자동)
        // ★ IsFixed = true인 아티팩트는 제거하지 않음 (절대값 위치 유지)
        var artifactItems = new List<InventoryItem>();
        var availableSlots = individual.GetEmptySlotIndices().ToList();
        
        for (int i = 0; i < individual.Slots.Length; i++)
        {
            if (individual.Slots[i]?.IsArtifact == true)
            {
                var artifactItem = individual.Slots[i]!;
                
                // ★ 고정된 아티팩트는 제거하지 않음
                if (artifactItem.IsFixed)
                {
                    // availableSlots에서 해당 슬롯 제거 (이미 사용 중)
                    availableSlots.Remove(i);
                    continue;
                }
                
                artifactItems.Add(artifactItem);
                individual.ClearSlot(i);
            }
        }
        
        // ★ 더미가 아닌 실제 artifacts 사용 (IsCaldrayKey, IsWhitePaper 등 확인 위해)
        FillArtifactsByBuff(individual, artifactItems, artifacts, slabs, availableSlots, new List<int>());
    }
}
