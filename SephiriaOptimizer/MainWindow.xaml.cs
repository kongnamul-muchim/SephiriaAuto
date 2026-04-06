using System.Windows;
using SephiriaOptimizer.Algorithms;
using SephiriaOptimizer.Services;
using SephiriaOptimizer.ViewModels;

namespace SephiriaOptimizer;

/// <summary>
/// MainWindow.xaml 에 대한 상호 작용 논리
/// </summary>
public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;
    
    public MainWindow()
    {
        // 서비스 초기화
        var scoreCalculator = new InventoryScoreCalculator();
        var dataLoader = new CsvDataLoader();
        var searchViewModel = new SearchViewModel(dataLoader);
        var optimizerService = new OptimizerService(scoreCalculator);
        
        _viewModel = new MainViewModel(optimizerService, searchViewModel);
        
        InitializeComponent();
        DataContext = _viewModel;
        
        // 데이터 로드
        _ = _viewModel.InitializeAsync();
    }
}
