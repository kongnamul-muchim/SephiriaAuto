using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using SephiriaOptimizer.Utils;

namespace SephiriaOptimizer;

/// <summary>
/// DI 컨테이너 설정 및 앱 시작
/// </summary>
public partial class App : Application
{
    private void Log(string message) => Logger.Info(message);

    /// <summary>전역 DI 서비스 프로바이더</summary>
    public static IServiceProvider Services { get; private set; } = null!;
    
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        
        try
        {
            Log("App: OnStartup 시작");
            
            // DI 컨테이너 설정 — DependencyInjection.AddServices()에서 모든 등록 담당
            Services = new ServiceCollection()
                .AddServices()
                .BuildServiceProvider();
            
            Log("App: DI 컨테이너 설정 완료");
            
            // MainWindow 표시
            var mainWindow = Services.GetRequiredService<MainWindow>();
            Log("App: MainWindow 인스턴스 생성 완료");
            
            mainWindow.Show();
            Log("App: MainWindow Show 완료");
        }
        catch (Exception ex)
        {
            Logger.ErrorWithStackTrace("App: FATAL ERROR", ex);
            MessageBox.Show($"앱 시작 중 오류 발생:\n{ex.Message}\n\n{ex.StackTrace}", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown();
        }
    }
}
