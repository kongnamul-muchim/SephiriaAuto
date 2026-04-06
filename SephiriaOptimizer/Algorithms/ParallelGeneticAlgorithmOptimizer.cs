using System.Diagnostics;
using SephiriaOptimizer.Models;
using SephiriaOptimizer.Services;

namespace SephiriaOptimizer.Algorithms;

/// <summary>
/// 병렬 처리를 사용한 유전 알고리즘 최적화 (성능 개선 버전)
/// </summary>
public class ParallelGeneticAlgorithmOptimizer
{
    private readonly IScoreCalculator _scoreCalculator;
    private readonly Random _random = new();
    private readonly object _lock = new();
    
    // 성능 개선 파라미터
    private const int PopulationSize = 300;
    private const int EliteCount = 30;
    private const double MutationRate = 0.15;
    private const double CrossoverRate = 0.75;
    private const int MaxGenerations = 150;
    private const int StallGenerationLimit = 30;
    
    public ParallelGeneticAlgorithmOptimizer(IScoreCalculator scoreCalculator)
    {
        _scoreCalculator = scoreCalculator;
    }
    
    /// <summary>
    /// 병렬 유전 알고리즘 실행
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
        
        progress?.Report("병렬 최적화 시작...");
        
        // 1. 초기 집단 생성 (병렬)
        var population = await Task.Run(() => 
            Enumerable.Range(0, PopulationSize)
                .Select(_ => CreateRandomIndividual(initialInventory, artifacts, slabs))
                .ToList(), cancellationToken
        );
        
        // 2. 초기 적합도 평가 (병렬)
        var (fitnesses, evalCount1) = await EvaluatePopulationParallel(population, artifacts, slabs, cancellationToken);
        evaluatedCount += evalCount1;
        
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
            
            // 4. 새 세대 생성 (병렬)
            var newPopulation = await Task.Run(() =>
            {
                var nextGen = new List<InventoryState>();
                
                // 엘리트 보존
                var eliteIndices = GetEliteIndices(fitnesses, EliteCount);
                foreach (var idx in eliteIndices)
                {
                    nextGen.Add(population[idx].Clone());
                }
                
                // 교차 및 변이
                while (nextGen.Count < PopulationSize)
                {
                    var parent1 = TournamentSelect(population, fitnesses);
                    var parent2 = TournamentSelect(population, fitnesses);
                    
                    InventoryState child;
                    
                    if (_random.NextDouble() < CrossoverRate)
                    {
                        child = Crossover(parent1, parent2);
                    }
                    else
                    {
                        child = _random.Next(2) == 0 ? parent1.Clone() : parent2.Clone();
                    }
                    
                    if (_random.NextDouble() < MutationRate)
                    {
                        Mutate(child, artifacts, slabs);
                    }
                    
                    nextGen.Add(child);
                }
                
                return nextGen;
            }, cancellationToken);
            
            population = newPopulation;
            
            // 5. 적합도 평가 (병렬)
            var (newFitnesses, evalCount2) = await EvaluatePopulationParallel(population, artifacts, slabs, cancellationToken);
            fitnesses = newFitnesses;
            evaluatedCount += evalCount2;
            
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
            
            if ((generation + 1) % 20 == 0)
            {
                progress?.Report($"세대 {generation + 1}: 최고점 {bestEverScore:F2}");
            }
            
            await Task.Delay(5, cancellationToken);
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
    /// 병렬 적합도 평가
    /// </summary>
    private async Task<(double[] fitnesses, int evaluatedCount)> EvaluatePopulationParallel(
        List<InventoryState> population,
        IReadOnlyList<Artifact> artifacts,
        IReadOnlyList<Slab> slabs,
        CancellationToken cancellationToken
    )
    {
        var fitnesses = new double[population.Count];
        int evaluatedCount = 0;
        
        await Task.Run(() =>
        {
            var options = new ParallelOptions
            {
                MaxDegreeOfParallelism = Environment.ProcessorCount,
                CancellationToken = cancellationToken
            };
            
            Parallel.For(0, population.Count, options, i =>
            {
                if (!population[i].IsValid(artifacts))
                {
                    fitnesses[i] = 0;
                }
                else
                {
                    fitnesses[i] = _scoreCalculator.Calculate(population[i], artifacts, slabs);
                }
                
                Interlocked.Increment(ref evaluatedCount);
            });
        }, cancellationToken);
        
        return (fitnesses, evaluatedCount);
    }
    
    // 나머지 메서드들은 GeneticAlgorithmOptimizer 와 동일
    private InventoryState CreateRandomIndividual(InventoryState template, IReadOnlyList<Artifact> artifacts, IReadOnlyList<Slab> slabs)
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
            if (_random.NextDouble() < 0.5)
            {
                allItems.Add((ItemType.Artifact, artifact.Id));
            }
        }
        
        for (int i = 0; i < slabs.Count; i++)
        {
            if (_random.NextDouble() < 0.3)
            {
                allItems.Add((ItemType.Slab, i));
            }
        }
        
        allItems = allItems.OrderBy(x => _random.Next()).ToList();
        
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
    
    private List<int> GetEliteIndices(double[] fitnesses, int count)
    {
        return fitnesses
            .Select((f, i) => (Index: i, Fitness: f))
            .OrderByDescending(x => x.Fitness)
            .Take(count)
            .Select(x => x.Index)
            .ToList();
    }
    
    private InventoryState TournamentSelect(List<InventoryState> population, double[] fitnesses)
    {
        var indices = Enumerable.Range(0, population.Count).OrderBy(_ => _random.Next()).Take(3).ToList();
        var bestIndex = indices.OrderByDescending(i => fitnesses[i]).First();
        return population[bestIndex];
    }
    
    private InventoryState Crossover(InventoryState parent1, InventoryState parent2)
    {
        var child = new InventoryState(parent1.Width, parent1.Height);
        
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
    
    private void Mutate(InventoryState individual, IReadOnlyList<Artifact> artifacts, IReadOnlyList<Slab> slabs)
    {
        var emptySlots = individual.GetEmptySlotIndices().ToList();
        var occupiedSlots = individual.GetArtifactSlotIndices().Concat(individual.SlabSlotIndices).ToList();
        
        if (occupiedSlots.Count > 0 && emptySlots.Count > 0)
        {
            var fromSlot = occupiedSlots[_random.Next(occupiedSlots.Count)];
            var toSlot = emptySlots[_random.Next(emptySlots.Count)];
            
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
            if (_random.NextDouble() < 0.2)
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
            if (_random.NextDouble() < 0.1)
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
