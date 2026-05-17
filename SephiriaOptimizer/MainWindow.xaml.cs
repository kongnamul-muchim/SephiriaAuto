using System.Windows;
using System.Windows.Controls;
using SephiriaOptimizer.Models;
using SephiriaOptimizer.Services;
using SephiriaOptimizer.Utils;
using SephiriaOptimizer.ViewModels;

namespace SephiriaOptimizer;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;
    
    
    private void Log(string message) => Logger.Info(message);

    public MainWindow(MainViewModel viewModel)
    {
        try
        {
            Log("MainWindow: 생성자 시작");
            InitializeComponent();
            Log("MainWindow: InitializeComponent 완료");
            
            _viewModel = viewModel;
            DataContext = viewModel;
            Log($"MainWindow DataContext 설정됨");
            
            // SearchBox에 ViewModel 설정
            SearchBox.SetViewModels(viewModel.SearchViewModel, viewModel);
            Log("MainWindow: SearchBox ViewModel 설정 완료");
            
            ExtraSlotsSlider.ValueChanged += ExtraSlotsSlider_ValueChanged;
            Log($"MainWindow 초기화 완료");
            
            // 초기화 후 메시지 표시
            _ = InitializeAndShowMessage();
        }
        catch (Exception ex)
        {
            Log($"MainWindow: ERROR - {ex.Message}");
            Log($"MainWindow: StackTrace - {ex.StackTrace}");
            if (ex.InnerException != null)
            {
                Log($"MainWindow: InnerException - {ex.InnerException.Message}");
            }
            throw;
        }
    }
    
    private async Task InitializeAndShowMessage()
    {
        try
        {
            Log("MainWindow: InitializeAsync 시작");
            await _viewModel.InitializeAsync();
            Log("MainWindow: InitializeAsync 완료");
        }
        catch (Exception ex)
        {
            Log($"MainWindow: InitializeAsync ERROR - {ex.Message}");
            Log($"MainWindow: StackTrace - {ex.StackTrace}");
            if (ex.InnerException != null)
            {
                Log($"MainWindow: InnerException - {ex.InnerException.Message}");
            }
        }
    }
    
    private void ExtraSlotsSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        int extra = (int)e.NewValue;
        int total = 24 + extra;
        
        _viewModel.ExtraSlots = extra;
        _viewModel.ResizeSlots(total);
    }
    
    private void ItemList_ContextMenuOpening(object sender, ContextMenuEventArgs e)
    {
        // 컨텍스트 메뉴 열기 이벤트
    }
    
    private void RemoveMenuItem_Click(object sender, RoutedEventArgs e)
    {
        // 아이템 풀에서 제거
        if (ItemList.SelectedItem is ItemPoolEntry entry)
        {
            _viewModel.RemoveItemFromPool(entry.ItemId);
        }
    }
    
    private void DecreaseLevel_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button button && button.Tag is int itemId)
        {
            _viewModel.DecreaseLevel(itemId);
        }
    }
    
    private void IncreaseLevel_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button button && button.Tag is int itemId)
        {
            _viewModel.IncreaseLevel(itemId);
        }
    }
    
    private void TogglePriority_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button button && button.Tag is int itemId)
        {
            _viewModel.TogglePriority(itemId);
        }
    }
    
    private void ComboBox_SelectionChanged(object sender, RoutedEventArgs e)
    {
        if (sender is ComboBox comboBox && comboBox.Tag is int itemId)
        {
            var selectedCombo = comboBox.SelectedItem as ComboBoxItem;
            var comboValue = selectedCombo?.Content?.ToString();
            
            // 빈 문자열이면 null로 처리
            if (string.IsNullOrEmpty(comboValue))
                comboValue = null;
            
            _viewModel.SetCombo(itemId, comboValue);
        }
    }
    
    private void ItemList_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        // 더블 클릭으로 우선 강화 토글
        if (ItemList.SelectedItem is ItemPoolEntry entry)
        {
            if (entry.Item.Type == ItemType.Artifact)
            {
                _viewModel.TogglePriority(entry.ItemId);
            }
        }
    }
}
