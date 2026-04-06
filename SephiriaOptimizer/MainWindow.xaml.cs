using System.Windows;
using SephiriaOptimizer.ViewModels;

namespace SephiriaOptimizer;

/// <summary>
/// MainWindow 에 대한 상호 작용 논리
/// </summary>
public partial class MainWindow : Window
{
    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        
        // 데이터 로드
        _ = viewModel.InitializeAsync();
    }
}
