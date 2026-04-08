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
    protected readonly Random Random = new();
    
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
            
            if (stallCount >= StallGenerationLimit)
            {
                progress?.Report($"{generation + 1} 세대에서 수렴 (점수: {bestEverScore:F2})");
                break;
            }
            
            if ((generation + 1) % 10 == 0)
            {
                progress?.Report($"세대 {generation + 1}: 최고점 {bestEverScore:F2}");
            }
            
            await Task.Delay(10, cancellationToken);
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
    /// 초기 집단 생성 (재정의 가능)
    /// </summary>
    protected virtual Task<List<InventoryState>> InitializePopulationAsync(
        InventoryState template,
        IReadOnlyList<Artifact> artifacts,
        IReadOnlyList<Slab> slabs,
        CancellationToken cancellationToken
    )
    {
        var population = new List<InventoryState>(PopulationSize);
        
        for (int i = 0; i < PopulationSize; i++)
        {
            var individual = CreateRandomIndividual(template, artifacts, slabs, new List<int>());
            population.Add(individual);
        }
        
        return Task.FromResult(population);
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
    /// 적합도 평가 (재정의 가능) - 병렬 처리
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
        
        Parallel.For(0, population.Count, new ParallelOptions 
        { 
            CancellationToken = cancellationToken,
            MaxDegreeOfParallelism = Environment.ProcessorCount
        }, i =>
        {
            fitnesses[i] = ScoreCalculator.Calculate(population[i], artifacts, slabs);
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
        var individual = new InventoryState(template.Width, template.Height);
        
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
                individual.SetItem(bestSlot, new InventoryItem(
                    ItemType.Slab, 
                    slabItem.DataId, 
                    0, 
                    Random.Next(4)  // 회전 무작위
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
        // 1. 버프 슬롯 계산: 각 슬롯이 받을 총 레벨 보너스
        var buffMap = new Dictionary<int, int>();
        foreach (var slot in availableSlots)
        {
            buffMap[slot] = 0;
        }
        
        // IGNORE 범위 추적
        var ignoreSlots = new HashSet<int>();
        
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
                // IGNORE 효과 추적
                if (effect.IsIgnore)
                {
                    var targetIndices = GetTargetSlotIndices(slabIndex, effect, individual);
                    foreach (var targetIndex in targetIndices)
                    {
                        if (availableSlots.Contains(targetIndex))
                            ignoreSlots.Add(targetIndex);
                    }
                    continue;
                }
                
                if (effect.Modifier <= 0) continue; // 음수 효과는 버프 계산에서 제외
                
                var targetIndices2 = GetTargetSlotIndices(slabIndex, effect, individual);
                foreach (var targetIndex in targetIndices2)
                {
                    if (buffMap.ContainsKey(targetIndex))
                    {
                        buffMap[targetIndex] += effect.Modifier;
                    }
                }
            }
        }
        
        // 2. 아티팩트를 BaseLevel 내림차순으로 정렬
        var sortedArtifacts = artifacts2Place.OrderByDescending(a => a.BaseLevel).ToList();
        
        // 3. 제약 아티펙트, 우선 강화 아티펙트, 일반 아티펙트 분리
        var constrainedArtifacts = new List<(InventoryItem item, Artifact artifactDef)>();
        var priorityArtifacts = new List<(InventoryItem item, Artifact artifactDef)>();
        var normalArtifacts = new List<(InventoryItem item, Artifact artifactDef)>();
        
        foreach (var item in sortedArtifacts)
        {
            if (item.DataId >= 0 && item.DataId < artifactDefs.Count)
            {
                var artifactDef = artifactDefs[item.DataId];
                
                // 순서: 제약 > 우선 강화 > 일반
                if (artifactDef.HasConstraint)
                    constrainedArtifacts.Add((item, artifactDef));
                else if (priorityArtifactIds.Contains(item.DataId))
                    priorityArtifacts.Add((item, artifactDef));
                else
                    normalArtifacts.Add((item, artifactDef));
            }
            else
            {
                normalArtifacts.Add((item, null!));
            }
        }
        
        // 4. IGNORE 로직 결정
        bool hasIgnoreSlab = ignoreSlots.Count > 0;
        bool hasConstrainedArtifact = constrainedArtifacts.Count > 0;
        bool needAskUser = false;
        
        // 5-1. IGNORE 있음 + 제약 아티펙트 있음: IGNORE 범위에 제약 아티펙트 우선 배치
        if (hasIgnoreSlab && hasConstrainedArtifact)
        {
            var remainingAvailableSlots = availableSlots.ToList();
            var ignoreSlotList = ignoreSlots.ToList();
            
            foreach (var (item, artifactDef) in constrainedArtifacts)
            {
                if (artifactDef == null || !artifactDef.HasConstraint) continue;
                
                // IGNORE 범위 안에서 제약 조건을 만족하는 슬롯 찾기
                var validSlotsInIgnore = ignoreSlotList.Where(slot =>
                    individual.CheckArtifactConstraint(slot, artifactDef)).ToList();
                
                if (validSlotsInIgnore.Count > 0)
                {
                    // 가장 높은 버프를 주는 슬롯 선택
                    var bestSlot = validSlotsInIgnore.OrderByDescending(s => buffMap.GetValueOrDefault(s, 0)).First();
                    
                    individual.SetItem(bestSlot, item);
                    remainingAvailableSlots.Remove(bestSlot);
                    ignoreSlotList.Remove(bestSlot);
                }
                else
                {
                    // IGNORE 범위 밖에서 제약 조건 만족하는 슬롯 찾기
                    var otherSlots = remainingAvailableSlots.Where(slot =>
                        !ignoreSlots.Contains(slot) &&
                        individual.CheckArtifactConstraint(slot, artifactDef)).ToList();
                    
                    if (otherSlots.Count > 0)
                    {
                        var bestSlot = otherSlots.OrderByDescending(s => buffMap.GetValueOrDefault(s, 0)).First();
                        individual.SetItem(bestSlot, item);
                        remainingAvailableSlots.Remove(bestSlot);
                    }
                }
            }
            
            // 일반 아티펙트는 남은 슬롯에 배치 (우선 강화 → 일반 순서)
            var remainingSlots = remainingAvailableSlots.ToList();
            var buffSlots = remainingSlots.OrderByDescending(s => buffMap.GetValueOrDefault(s, 0)).ToList();
            
            // 우선 강화 아티펙트 먼저 배치
            foreach (var (item, _) in priorityArtifacts)
            {
                if (buffSlots.Count == 0) break;
                
                var slot = buffSlots[0];
                buffSlots.RemoveAt(0);
                
                individual.SetItem(slot, item);
                remainingSlots.Remove(slot);
            }
            
            // 일반 아티펙트 배치
            foreach (var (item, _) in normalArtifacts)
            {
                if (buffSlots.Count == 0) break;
                
                var slot = buffSlots[0];
                buffSlots.RemoveAt(0);
                
                individual.SetItem(slot, item);
                remainingSlots.Remove(slot);
            }
            
            // 남은 아티펙트는 빈 슬롯에 무작위 배치
            var finalSlots = remainingSlots.OrderBy(x => Random.Next()).ToList();
            foreach (var (item, _) in constrainedArtifacts)
            {
                if (finalSlots.Count == 0) break;
                if (!individual.Slots.Any(s => s?.DataId == item.DataId && s?.Type == ItemType.Artifact))
                {
                    var slot = finalSlots[0];
                    finalSlots.RemoveAt(0);
                    individual.SetItem(slot, item);
                }
            }
        }
        // 5-2. IGNORE 있음 + 제약 아티펙트 없음: 일반 칸으로 사용
        else if (hasIgnoreSlab && !hasConstrainedArtifact)
        {
            needAskUser = true;
            // 일반 아티펙트 배치 로직으로 진행 (IGNORE는 일반 버프처럼 사용)
            // 제약 아티펙트 → 우선 강화 → 일반 아티펙트 순서
            var remainingAvailableSlots = availableSlots.ToList();
            
            // 제약 아티팩트 배치
            foreach (var (item, artifactDef) in constrainedArtifacts)
            {
                if (artifactDef == null || !artifactDef.HasConstraint) continue;
                
                var validSlots = remainingAvailableSlots.Where(slot =>
                    individual.CheckArtifactConstraint(slot, artifactDef)).ToList();
                
                if (validSlots.Count > 0)
                {
                    var bestSlot = validSlots.OrderByDescending(s => buffMap.GetValueOrDefault(s, 0)).First();
                    
                    individual.SetItem(bestSlot, item);
                    remainingAvailableSlots.Remove(bestSlot);
                }
            }
            
            // 남은 슬롯을 버프 순으로 정렬
            var buffSlots2 = remainingAvailableSlots.OrderByDescending(s => buffMap.GetValueOrDefault(s, 0)).ToList();
            
            // 우선 강화 아티펙트 먼저 배치
            foreach (var (item, _) in priorityArtifacts)
            {
                if (buffSlots2.Count == 0) break;
                
                var slot = buffSlots2[0];
                buffSlots2.RemoveAt(0);
                
                individual.SetItem(slot, item);
                remainingAvailableSlots.Remove(slot);
            }
            
            // 일반 아티펙트 배치
            foreach (var (item, _) in normalArtifacts)
            {
                if (buffSlots2.Count == 0) break;
                
                var slot = buffSlots2[0];
                buffSlots2.RemoveAt(0);
                
                individual.SetItem(slot, item);
                remainingAvailableSlots.Remove(slot);
            }
            
            // 남은 아티펙트는 빈 슬롯에 무작위 배치
            var finalSlots2 = remainingAvailableSlots.OrderBy(x => Random.Next()).ToList();
            foreach (var (item, _) in constrainedArtifacts)
            {
                if (finalSlots2.Count == 0) break;
                
                if (!individual.Slots.Any(s => s?.DataId == item.DataId && s?.Type == ItemType.Artifact))
                {
                    var slot = finalSlots2[0];
                    finalSlots2.RemoveAt(0);
                    individual.SetItem(slot, item);
                }
            }
        }
        // 5-3. IGNORE 없음: 기존 로직
        else if (!hasIgnoreSlab)
        {
            // 기존 로직: 제약 아티펙트 → 우선 강화 → 일반 아티펙트
            var remainingAvailableSlots = availableSlots.ToList();
            
            // 제약 아티팩트 배치
            foreach (var (item, artifactDef) in constrainedArtifacts)
            {
                if (artifactDef == null || !artifactDef.HasConstraint) continue;
                
                var validSlots = remainingAvailableSlots.Where(slot =>
                    individual.CheckArtifactConstraint(slot, artifactDef)).ToList();
                
                if (validSlots.Count > 0)
                {
                    var bestSlot = validSlots.OrderByDescending(s => buffMap.GetValueOrDefault(s, 0)).First();
                    
                    individual.SetItem(bestSlot, item);
                    remainingAvailableSlots.Remove(bestSlot);
                }
            }
            
            // 남은 슬롯을 버프 순으로 정렬
            var buffSlots3 = remainingAvailableSlots.OrderByDescending(s => buffMap.GetValueOrDefault(s, 0)).ToList();
            
            // 우선 강화 아티펙트 먼저 배치
            foreach (var (item, _) in priorityArtifacts)
            {
                if (buffSlots3.Count == 0) break;
                
                var slot = buffSlots3[0];
                buffSlots3.RemoveAt(0);
                
                individual.SetItem(slot, item);
                remainingAvailableSlots.Remove(slot);
            }
            
            // 일반 아티펙트 배치
            foreach (var (item, _) in normalArtifacts)
            {
                if (buffSlots3.Count == 0) break;
                
                var slot = buffSlots3[0];
                buffSlots3.RemoveAt(0);
                
                individual.SetItem(slot, item);
                remainingAvailableSlots.Remove(slot);
            }
            
            // 남은 아티펙트는 빈 슬롯에 무작위 배치
            var finalSlots3 = remainingAvailableSlots.OrderBy(x => Random.Next()).ToList();
            foreach (var (item, _) in constrainedArtifacts)
            {
                if (finalSlots3.Count == 0) break;
                
                if (!individual.Slots.Any(s => s?.DataId == item.DataId && s?.Type == ItemType.Artifact))
                {
                    var slot = finalSlots3[0];
                    finalSlots3.RemoveAt(0);
                    individual.SetItem(slot, item);
                }
            }
        }
        
        return needAskUser;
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
        var child = new InventoryState(parent1.Width, parent1.Height);
        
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
        var artifactsToPlace = new List<InventoryItem>();
        for (int i = 0; i < parent1.Slots.Length; i++)
        {
            if (parent1.Slots[i]?.IsArtifact == true)
                artifactsToPlace.Add(parent1.Slots[i]!);
        }
        
        var availableSlots = Enumerable.Range(0, child.Slots.Length).ToList();
        
        // 석판 교차: parent1의 석판 목록을 기준으로, 각 석판의 위치를 parent1 또는 parent2에서 선택
        // 1. parent1의 각 석판에 대해: 50% 확률로 parent1 위치, 50%로 parent2에서 같은 DataId 석판 위치
        var childSlabs = new List<InventoryItem>();
        var usedSlots = new HashSet<int>();
        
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
            
            child.SetItem(chosenSlot, item1);
            usedSlots.Add(chosenSlot);
            availableSlots.Remove(chosenSlot);
            childSlabs.Add(item1);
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
        
        // 아티팩트 재배치 (변경된 석판 위치에 맞춰 자동)
        var artifactItems = new List<InventoryItem>();
        var availableSlots = individual.GetEmptySlotIndices().ToList();
        
        for (int i = 0; i < individual.Slots.Length; i++)
        {
            if (individual.Slots[i]?.IsArtifact == true)
            {
                artifactItems.Add(individual.Slots[i]!);
                individual.ClearSlot(i);
            }
        }
        
        // 아티팩트 정의를 더미로 생성 (BaseLevel 정보용)
        var artifactDefs = new List<Artifact>();
        foreach (var item in artifactItems)
        {
            artifactDefs.Add(new Artifact(item.DataId, "더미", item.BaseLevel, false, null));
        }
        
        FillArtifactsByBuff(individual, artifactItems, artifactDefs, slabs, availableSlots, new List<int>());
    }
    
    /// <summary>
    /// 석판 효과의 대상 슬롯 인덱스들을 반환
    /// </summary>
    private static IEnumerable<int> GetTargetSlotIndices(int slotIdx, SlabEffect effect, InventoryState inventory)
    {
        if (effect.OffsetCol == SlabEffectCoords.AllColumn && effect.OffsetRow == 0)
        {
            var (col, _) = SlotMath.ToCoord(slotIdx, inventory.Width);
            foreach (var idx in SlotMath.GetColumnIndices(col, inventory.Width, inventory.Height))
                yield return idx;
            yield break;
        }
        
        if (effect.OffsetCol == 0 && effect.OffsetRow == SlabEffectCoords.AllRow)
        {
            var (_, row) = SlotMath.ToCoord(slotIdx, inventory.Width);
            foreach (var idx in SlotMath.GetRowIndices(row, inventory.Width))
                yield return idx;
            yield break;
        }
        
        if (effect.OffsetCol == SlabEffectCoords.SpecialRowBase)
        {
            if (effect.OffsetRow == 0)
            {
                foreach (var idx in SlotMath.GetRowIndices(0, inventory.Width))
                    yield return idx;
                yield break;
            }
            else if (effect.OffsetRow == 1)
            {
                foreach (var idx in SlotMath.GetRowIndices(inventory.Height - 1, inventory.Width))
                    yield return idx;
                yield break;
            }
        }
        
        if (effect.OffsetCol == SlabEffectCoords.Diagonal)
        {
            foreach (var idx in SlotMath.GetDiagonalSlashIndices(slotIdx, inventory.Width, inventory.Height))
                yield return idx;
            yield break;
        }
        
        int targetIndex = SlotMath.ApplyOffset(slotIdx, effect.OffsetCol, effect.OffsetRow, inventory.Width, inventory.Height);
        
        if (targetIndex >= 0)
            yield return targetIndex;
    }
}
