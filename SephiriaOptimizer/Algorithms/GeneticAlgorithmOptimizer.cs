using SephiriaOptimizer.Models;
using SephiriaOptimizer.Services;
using SephiriaOptimizer.Utils;

namespace SephiriaOptimizer.Algorithms;

/// <summary>
/// 유전 알고리즘을 사용한 빠른 최적화
/// </summary>
public class GeneticAlgorithmOptimizer
{
    private readonly IScoreCalculator _scoreCalculator;
    private readonly Random _random = new();
    
    // 유전 알고리즘 파라미터
    private const int PopulationSize = 200;        // 집단 크기
    private const int EliteCount = 20;             // 엘리트 보존 수 (10%)
    private const double MutationRate = 0.1;       // 변이 확률 (10%)
    private const double CrossoverRate = 0.7;      // 교차 확률 (70%)
    private const int MaxGenerations = 100;        // 최대 세대 수
    private const int StallGenerationLimit = 20;   // 개선 없으면 종료할 세대 수
    
    public GeneticAlgorithmOptimizer(IScoreCalculator scoreCalculator)
    {
        _scoreCalculator = scoreCalculator;
    }
    
    /// <summary>
    /// 유전 알고리즘 실행
    /// </summary>
    public async Task<OptimizationResult> RunAsync(
        InventoryState initialInventory,
        IReadOnlyList<Artifact> artifacts,
        IReadOnlyList<Slab> slabs,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default
    )
    {
        var startTime = DateTime.Now;
        int evaluatedCount = 0;
        int bestGeneration = 0;
        
        // 1. 초기 집단 생성
        var population = InitializePopulation(initialInventory, artifacts, slabs);
        
        // 2. 초기 적합도 평가
        var fitnesses = EvaluatePopulation(population, artifacts, slabs, ref evaluatedCount);
        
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
            
            // 4. 선택: 토너먼트 선택 + 엘리트 보존
            var newPopulation = new List<InventoryState>();
            
            // 엘리트 보존
            var eliteIndices = GetEliteIndices(fitnesses, EliteCount);
            foreach (var idx in eliteIndices)
            {
                newPopulation.Add(population[idx].Clone());
            }
            
            // 5. 교차 및 변이로 새 개체 생성
            while (newPopulation.Count < PopulationSize)
            {
                var parent1 = TournamentSelect(population, fitnesses);
                var parent2 = TournamentSelect(population, fitnesses);
                
                InventoryState child;
                
                // 교차
                if (_random.NextDouble() < CrossoverRate)
                {
                    child = Crossover(parent1, parent2);
                }
                else
                {
                    child = _random.Next(2) == 0 ? parent1.Clone() : parent2.Clone();
                }
                
                // 변이
                if (_random.NextDouble() < MutationRate)
                {
                    Mutate(child, artifacts, slabs);
                }
                
                newPopulation.Add(child);
            }
            
            population = newPopulation;
            
            // 6. 적합도 평가
            fitnesses = EvaluatePopulation(population, artifacts, slabs, ref evaluatedCount);
            
            // 7. 최고 개체 찾기
            var (genBest, genBestScore) = FindBest(population, fitnesses);
            
            if (genBestScore > bestEverScore)
            {
                bestEver = genBest.Clone();
                bestEverScore = genBestScore;
                bestGeneration = generation;
                stallCount = 0;
                
                progress?.Report($"세대 {generation + 1}: 신규 최고점 {bestEverScore:F2}");
            }
            else
            {
                stallCount++;
            }
            
            // 8. 수렴 판정 (20 세대 동안 개선 없으면 종료)
            if (stallCount >= StallGenerationLimit)
            {
                progress?.Report($"{generation + 1} 세대에서 수렴 (점수: {bestEverScore:F2})");
                break;
            }
            
            // 10 세대마다 진행 상황 보고
            if ((generation + 1) % 10 == 0)
            {
                progress?.Report($"세대 {generation + 1}: 최고점 {bestEverScore:F2}");
            }
            
            // 0.1 초 쉬면서 UI 응답성 유지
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
    /// 초기 집단 생성
    /// </summary>
    private List<InventoryState> InitializePopulation(InventoryState template, IReadOnlyList<Artifact> artifacts, IReadOnlyList<Slab> slabs)
    {
        var population = new List<InventoryState>(PopulationSize);
        
        for (int i = 0; i < PopulationSize; i++)
        {
            var individual = CreateRandomIndividual(template, artifacts, slabs);
            population.Add(individual);
        }
        
        return population;
    }
    
    /// <summary>
    /// 무작위 개체 생성
    /// </summary>
    private InventoryState CreateRandomIndividual(InventoryState template, IReadOnlyList<Artifact> artifacts, IReadOnlyList<Slab> slabs)
    {
        var individual = new InventoryState(template.Width, template.Height);
        var emptySlots = template.GetEmptySlotIndices().ToList();
        
        // 아티팩트와 석판을 무작위로 배치
        var allItems = new List<(ItemType Type, int Id)>();
        
        // 고유 아티팩트는 최대 1 개씩
        foreach (var artifact in artifacts.Where(a => a.IsUnique))
        {
            allItems.Add((ItemType.Artifact, artifact.Id));
        }
        
        // 비고유 아티팩트는 일부만
        foreach (var artifact in artifacts.Where(a => !a.IsUnique))
        {
            if (_random.NextDouble() < 0.5)  // 50% 확률로 포함
            {
                allItems.Add((ItemType.Artifact, artifact.Id));
            }
        }
        
        // 석판은 일부만 (너무 많으면 복잡해짐)
        for (int i = 0; i < slabs.Count; i++)
        {
            if (_random.NextDouble() < 0.3)  // 30% 확률로 포함
            {
                allItems.Add((ItemType.Slab, i));
            }
        }
        
        // 셔플
        allItems = allItems.OrderBy(x => _random.Next()).ToList();
        
        // 배치
        foreach (var item in allItems)
        {
            if (emptySlots.Count == 0) break;
            
            var slotIndex = emptySlots[_random.Next(emptySlots.Count)];
            emptySlots.Remove(slotIndex);
            
            individual.SetItem(slotIndex, new InventoryItem(
                Type: item.Type,
                DataId: item.Id,
                Level: item.Type == ItemType.Artifact ? artifacts[item.Id].MaxLevel : 0,
                Rotation: item.Type == ItemType.Slab ? _random.Next(4) : 0
            ));
        }
        
        return individual;
    }
    
    /// <summary>
    /// 집단 적합도 평가
    /// </summary>
    private double[] EvaluatePopulation(
        List<InventoryState> population,
        IReadOnlyList<Artifact> artifacts,
        IReadOnlyList<Slab> slabs,
        ref int evaluatedCount)
    {
        var fitnesses = new double[population.Count];
        
        for (int i = 0; i < population.Count; i++)
        {
            // 유효성 검사 (고유 아티팩트 중복 등)
            if (!population[i].IsValid(artifacts))
            {
                fitnesses[i] = 0;  // 무효한 개체는 페널티
            }
            else
            {
                fitnesses[i] = _scoreCalculator.Calculate(population[i], artifacts, slabs);
            }
            evaluatedCount++;
        }
        
        return fitnesses;
    }
    
    /// <summary>
    /// 최고 개체 찾기
    /// </summary>
    private (InventoryState individual, double score) FindBest(List<InventoryState> population, double[] fitnesses)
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
    /// 엘리트 선택 (상위 N 개)
    /// </summary>
    private List<int> GetEliteIndices(double[] fitnesses, int count)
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
    private InventoryState TournamentSelect(List<InventoryState> population, double[] fitnesses)
    {
        // 3 명 토너먼트
        var indices = Enumerable.Range(0, population.Count).OrderBy(_ => _random.Next()).Take(3).ToList();
        var bestIndex = indices.OrderByDescending(i => fitnesses[i]).First();
        return population[bestIndex];
    }
    
    /// <summary>
    /// 교차 연산 (균형 교차)
    /// </summary>
    private InventoryState Crossover(InventoryState parent1, InventoryState parent2)
    {
        var child = new InventoryState(parent1.Width, parent1.Height);
        
        // 각 슬롯마다 무작위로 부모 중 하나 선택
        for (int i = 0; i < parent1.Slots.Length; i++)
        {
            if (_random.NextDouble() < 0.5)
            {
                if (parent1.Slots[i] != null)
                    child.SetItem(i, parent1.Slots[i] with { });
            }
            else
            {
                if (parent2.Slots[i] != null)
                    child.SetItem(i, parent2.Slots[i] with { });
            }
        }
        
        return child;
    }
    
    /// <summary>
    /// 변이 연산
    /// </summary>
    private void Mutate(InventoryState individual, IReadOnlyList<Artifact> artifacts, IReadOnlyList<Slab> slabs)
    {
        // 1. 슬롯 무작위 변경
        var emptySlots = individual.GetEmptySlotIndices().ToList();
        var occupiedSlots = individual.GetArtifactSlotIndices().Concat(individual.SlabSlotIndices).ToList();
        
        if (occupiedSlots.Count > 0 && emptySlots.Count > 0)
        {
            // 아이템을 빈 슬롯으로 이동
            var fromSlot = occupiedSlots[_random.Next(occupiedSlots.Count)];
            var toSlot = emptySlots[_random.Next(emptySlots.Count)];
            
            var item = individual.Slots[fromSlot];
            if (item != null)
            {
                individual.ClearSlot(fromSlot);
                individual.SetItem(toSlot, item);
            }
        }
        
        // 2. 석판 회전 변경 (리스트 복사하여 순회)
        var slabIndices = individual.SlabSlotIndices.ToList();
        foreach (var slabIndex in slabIndices)
        {
            if (_random.NextDouble() < 0.2)  // 20% 확률로 회전
            {
                var item = individual.Slots[slabIndex];
                if (item != null)
                {
                    var newRotation = (item.Rotation + 1) % 4;
                    individual.SetItem(slabIndex, item with { Rotation = newRotation });
                }
            }
        }
        
        // 3. 아티팩트 레벨 조정
        var artifactIndices = individual.GetArtifactSlotIndices().ToList();
        foreach (var slotIndex in artifactIndices)
        {
            if (_random.NextDouble() < 0.1)  // 10% 확률로 레벨 변경
            {
                var item = individual.Slots[slotIndex];
                if (item != null)
                {
                    var artifact = artifacts[item.DataId];
                    var newLevel = Math.Clamp(item.Level + (_random.Next(3) - 1), 0, artifact.MaxLevel);
                    individual.SetItem(slotIndex, item with { Level = newLevel });
                }
            }
        }
    }
}
