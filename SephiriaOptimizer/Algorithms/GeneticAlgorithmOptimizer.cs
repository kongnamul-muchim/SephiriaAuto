using SephiriaOptimizer.Models;
using SephiriaOptimizer.Services;

namespace SephiriaOptimizer.Algorithms;

/// <summary>
/// 기본 유전 알고리즘 최적화
/// </summary>
public class GeneticAlgorithmOptimizer : GeneticAlgorithmOptimizerBase
{
    public GeneticAlgorithmOptimizer(IScoreCalculator scoreCalculator) 
        : base(scoreCalculator)
    {
    }
    
    // 기본 파라미터 사용
}
