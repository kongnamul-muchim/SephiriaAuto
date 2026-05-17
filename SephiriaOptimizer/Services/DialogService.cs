using System.Windows;

namespace SephiriaOptimizer.Services;

/// <summary>
/// IDialogService 구현체 (실제 WPF MessageBox 사용)
/// View에 종속되므로 WPF 프로젝트에 위치
/// </summary>
public class DialogService : IDialogService
{
    public void ShowInfo(string message, string title = "알림")
        => MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Information);

    public void ShowWarning(string message, string title = "경고")
        => MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Warning);

    public void ShowError(string message, string title = "오류")
        => MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Error);

    public bool ShowConfirm(string message, string title = "확인")
        => MessageBox.Show(message, title, MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;
}
