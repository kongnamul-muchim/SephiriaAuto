using SephiriaOptimizer.Models;
using SephiriaOptimizer.Services;

namespace SephiriaOptimizer.Algorithms;

/// <summary>
/// 병렬 처리된 유전 알고리즘 최적화
/// </summary>
public class ParallelGeneticAlgorithmOptimizer : GeneticAlgorithmOptimizerBase
{
    // 성능 개선 파라미터
    protected override int PopulationSize => 300;
    protected override int EliteCount => 30;
    protected override double MutationRate => 0.15;
    protected override double CrossoverRate => 0.75;
    protected override int MaxGenerations => 150;
    protected override int StallGenerationLimit => 30;
    
    public ParallelGeneticAlgorithmOptimizer(IScoreCalculator scoreCalculator) 
        : base(scoreCalculator)
    {
    }
    
    /// <summary>
    /// 병렬 적합도 평가 + 캐싱
    /// </summary>
    protected override Task<double[]> EvaluatePopulationAsync(
        List<InventoryState> population,
        IReadOnlyList<Artifact> artifacts,
        IReadOnlyList<Slab> slabs,
        List<int> priorityArtifactIds,
        ref int evaluatedCount,
        CancellationToken cancellationToken
    )
    {
        var fitnesses = new double[population.Count];
        int localCount = 0;
        
        // 세대 전환마다 캐시 초기화
        CachedCalculator.ResetCache();
        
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
                fitnesses[i] = CachedCalculator.Calculate(population[i], artifacts, slabs);
            }
            
            Interlocked.Increment(ref localCount);
        });
        
        evaluatedCount += localCount;
        return Task.FromResult(fitnesses);
    }
    
    /// <summary>
    /// 병렬 다음 세대 생성
    /// </summary>
    protected override async Task<List<InventoryState>> CreateNextGenerationAsync(
        List<InventoryState> population,
        double[] fitnesses,
        IReadOnlyList<Artifact> artifacts,
        IReadOnlyList<Slab> slabs,
        List<int> priorityArtifactIds,
        CancellationToken cancellationToken
    )
    {
        return await Task.Run(() =>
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
                
                nextGen.Add(child);
            }
            
            return nextGen;
        }, cancellationToken);
    }
}
