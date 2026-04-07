using Microsoft.Extensions.DependencyInjection;
using SephiriaOptimizer.Algorithms;
using SephiriaOptimizer.Services;
using SephiriaOptimizer.Utils;
using SephiriaOptimizer.ViewModels;
using SephiriaOptimizer.Views;

namespace SephiriaOptimizer;

/// <summary>
/// DI 컨테이너 설정
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// 서비스 등록
    /// </summary>
    public static IServiceCollection AddServices(this IServiceCollection services)
    {
        // Services (싱글톤)
        services.AddSingleton<IScoreCalculator, InventoryScoreCalculator>();
        services.AddSingleton<IDataLoader, CsvDataLoader>();
        services.AddSingleton<SearchCompleter>();
        
        // Optimizers (스크oped - 상태 없음)
        services.AddScoped<IOptimizerService, OptimizerService>();
        services.AddScoped<GeneticAlgorithmOptimizer>();
        services.AddScoped<ParallelGeneticAlgorithmOptimizer>();
        services.AddScoped<BacktrackingOptimizer>();
        
        // ViewModels (일시적 - UI 바인딩용)
        services.AddTransient<SearchViewModel>();
        services.AddTransient<MainViewModel>();
        
        // Views (WPF 윈도우)
        services.AddTransient<MainWindow>();
        
        return services;
    }
    
    /// <summary>
    /// 서비스 컨테이너 빌드
    /// </summary>
    public static IServiceProvider BuildServiceProvider()
    {
        var services = new ServiceCollection();
        services.AddServices();
        return services.BuildServiceProvider();
    }
}
