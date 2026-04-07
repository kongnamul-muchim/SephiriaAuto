using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using SephiriaOptimizer.Algorithms;
using SephiriaOptimizer.Services;
using SephiriaOptimizer.ViewModels;

namespace SephiriaOptimizer;

/// <summary>
/// DI 컨테이너 설정 및 앱 시작
/// </summary>
public partial class App : Application
{
private void Log(string message)
    {
        try
        {
            var logPath = System.IO.Path.Combine(
                AppDomain.CurrentDomain.BaseDirectory,
                "debug.log");
            System.IO.File.AppendAllText(logPath, $"[{System.DateTime.Now:HH:mm:ss}] {message}\n");
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Log failed: {ex.Message}");
        }
    }

    public static IServiceProvider Services { get; private set; } = null!;
    
protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        
        try
        {
            Log("App: OnStartup 시작");
            
            // DI 컨테이너 설정
            var services = new ServiceCollection();
            
            // Services (싱글톤)
            services.AddSingleton<IScoreCalculator, InventoryScoreCalculator>();
            services.AddSingleton<IDataLoader, CsvDataLoader>();
            
            // Optimizer
            services.AddScoped<IOptimizerService, OptimizerService>();
            
            // ViewModels
            services.AddSingleton<MainViewModel>();
            services.AddTransient<SearchViewModel>();
            
            // Views
            services.AddSingleton<MainWindow>();
            
            Services = services.BuildServiceProvider();
            Log("App: DI 컨테이너 설정 완료");
            
            // MainWindow 표시
            var mainWindow = Services.GetRequiredService<MainWindow>();
            Log("App: MainWindow 인스턴스 생성 완료");
            
            mainWindow.Show();
            Log("App: MainWindow Show 완료");
        }
        catch (Exception ex)
        {
            Log($"App: FATAL ERROR - {ex.Message}");
            Log($"App: StackTrace - {ex.StackTrace}");
            if (ex.InnerException != null)
            {
                Log($"App: InnerException - {ex.InnerException.Message}");
                Log($"App: InnerException StackTrace - {ex.InnerException.StackTrace}");
            }
            MessageBox.Show($"앱 시작 중 오류 발생:\n{ex.Message}\n\n{ex.StackTrace}", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown();
        }
    }
}
