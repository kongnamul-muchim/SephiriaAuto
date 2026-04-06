using SephiriaOptimizer.Models;
using SephiriaOptimizer.Services;

namespace SephiriaOptimizer.Algorithms;

/// <summary>
/// 유전 알고리즘 기반 최적화의 공통 베이스 클래스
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
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default
    )
    {
        var startTime = DateTime.Now;
        int evaluatedCount = 0;
        
        // 1. 초기 집단 생성
        var population = await InitializePopulationAsync(initialInventory, artifacts, slabs, cancellationToken);
        
        // 2. 초기 적합도 평가
        var fitnesses = await EvaluatePopulationAsync(population, artifacts, slabs, ref evaluatedCount, cancellationToken);
        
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
            var newPopulation = await CreateNextGenerationAsync(population, fitnesses, artifacts, slabs, cancellationToken);
            population = newPopulation;
            
            // 5. 적합도 평가
            fitnesses = await EvaluatePopulationAsync(population, artifacts, slabs, ref evaluatedCount, cancellationToken);
            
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
            var individual = CreateRandomIndividual(template, artifacts, slabs);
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
                child = Crossover(parent1, parent2);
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
    /// 적합도 평가 (재정의 가능)
    /// </summary>
    protected virtual Task<double[]> EvaluatePopulationAsync(
        List<InventoryState> population,
        IReadOnlyList<Artifact> artifacts,
        IReadOnlyList<Slab> slabs,
        ref int evaluatedCount,
        CancellationToken cancellationToken
    )
    {
        var fitnesses = new double[population.Count];
        
        for (int i = 0; i < population.Count; i++)
        {
            if (!population[i].IsValid(artifacts))
            {
                fitnesses[i] = 0;
            }
            else
            {
                fitnesses[i] = ScoreCalculator.Calculate(population[i], artifacts, slabs);
            }
            evaluatedCount++;
        }
        
        return Task.FromResult(fitnesses);
    }
    
    /// <summary>
    /// 무작위 개체 생성
    /// </summary>
    protected InventoryState CreateRandomIndividual(InventoryState template, IReadOnlyList<Artifact> artifacts, IReadOnlyList<Slab> slabs)
    {
        var individual = new InventoryState(template.Width, template.Height);
        var emptySlots = template.GetEmptySlotIndices().ToList();
        
        var allItems = new List<(ItemType Type, int Id)>();
        
        foreach (var artifact in artifacts.Where(a => a.IsUnique))
        {
            allItems.Add((ItemType.Artifact, artifact.Id));
        }
        
        foreach (var artifact in artifacts.Where(a => !a.IsUnique))
        {
            if (Random.NextDouble() < 0.5)
            {
                allItems.Add((ItemType.Artifact, artifact.Id));
            }
        }
        
        for (int i = 0; i < slabs.Count; i++)
        {
            if (Random.NextDouble() < 0.3)
            {
                allItems.Add((ItemType.Slab, i));
            }
        }
        
        allItems = allItems.OrderBy(x => Random.Next()).ToList();
        
        foreach (var item in allItems)
        {
            if (emptySlots.Count == 0) break;
            
            var slotIndex = emptySlots[Random.Next(emptySlots.Count)];
            emptySlots.Remove(slotIndex);
            
            individual.SetItem(slotIndex, new InventoryItem(
                Type: item.Type,
                DataId: item.Id,
                Level: item.Type == ItemType.Artifact ? artifacts[item.Id].MaxLevel : 0,
                Rotation: item.Type == ItemType.Slab ? Random.Next(4) : 0
            ));
        }
        
        return individual;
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
    /// 교차 연산 (재정의 가능)
    /// </summary>
    protected virtual InventoryState Crossover(InventoryState parent1, InventoryState parent2)
    {
        var child = new InventoryState(parent1.Width, parent1.Height);
        
        for (int i = 0; i < parent1.Slots.Length; i++)
        {
            if (parent1.Slots[i] != null && Random.NextDouble() < 0.5)
            {
                child.SetItem(i, parent1.Slots[i] with { });
            }
            else if (parent2.Slots[i] != null)
            {
                child.SetItem(i, parent2.Slots[i] with { });
            }
        }
        
        return child;
    }
    
    /// <summary>
    /// 변이 연산 (재정의 가능)
    /// </summary>
    protected virtual void Mutate(InventoryState individual, IReadOnlyList<Artifact> artifacts, IReadOnlyList<Slab> slabs)
    {
        var emptySlots = individual.GetEmptySlotIndices().ToList();
        var occupiedSlots = individual.GetArtifactSlotIndices().Concat(individual.SlabSlotIndices).ToList();
        
        if (occupiedSlots.Count > 0 && emptySlots.Count > 0)
        {
            var fromSlot = occupiedSlots[Random.Next(occupiedSlots.Count)];
            var toSlot = emptySlots[Random.Next(emptySlots.Count)];
            
            var item = individual.Slots[fromSlot];
            if (item != null)
            {
                individual.ClearSlot(fromSlot);
                individual.SetItem(toSlot, item);
            }
        }
        
        var slabIndices = individual.SlabSlotIndices.ToList();
        foreach (var slabIndex in slabIndices)
        {
            if (Random.NextDouble() < 0.2)
            {
                var item = individual.Slots[slabIndex];
                if (item != null)
                {
                    var newRotation = (item.Rotation + 1) % 4;
                    individual.SetItem(slabIndex, item with { Rotation = newRotation });
                }
            }
        }
        
        var artifactIndices = individual.GetArtifactSlotIndices().ToList();
        foreach (var slotIndex in artifactIndices)
        {
            if (Random.NextDouble() < 0.1)
            {
                var item = individual.Slots[slotIndex];
                if (item != null)
                {
                    var artifact = artifacts[item.DataId];
                    var newLevel = Math.Clamp(item.Level + (Random.Next(3) - 1), 0, artifact.MaxLevel);
                    individual.SetItem(slotIndex, item with { Level = newLevel });
                }
            }
        }
    }
}
