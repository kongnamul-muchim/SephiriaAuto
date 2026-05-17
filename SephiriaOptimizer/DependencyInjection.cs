using Microsoft.Extensions.DependencyInjection;
using SephiriaOptimizer.Algorithms;
using SephiriaOptimizer.Services;
using SephiriaOptimizer.Utils;
using SephiriaOptimizer.ViewModels;
using SephiriaOptimizer.Views;

namespace SephiriaOptimizer;

/// <summary>
/// DI 컨테이너 설정 (App.xaml.cs에서 호출)
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// 모든 서비스를 DI 컨테이너에 등록
    /// </summary>
    public static IServiceCollection AddServices(this IServiceCollection services)
    {
        // ── Services (싱글톤: 상태 공유 or 인스턴스 하나로 충분) ──
        services.AddSingleton<IScoreCalculator, InventoryScoreCalculator>();
        services.AddSingleton<IDataLoader, CsvDataLoader>();
        services.AddSingleton<IDialogService, DialogService>();
        services.AddSingleton<SearchCompleter>();
        
        // ── Optimizer (Scoped: 요청마다 새 인스턴스, 상태 없음) ──
        services.AddScoped<IOptimizerService, OptimizerService>();
        
        // ── ViewModels ──
        services.AddSingleton<MainViewModel>();     // Singleton: MainWindow가 종료될 때까지 유지
        services.AddTransient<SearchViewModel>();   // Transient: 필요할 때마다 새로 생성
        
        // ── Views ──
        services.AddSingleton<MainWindow>();        // Singleton: WPF 창은 하나만
        
        return services;
    }
}
