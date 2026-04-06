using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using SephiriaOptimizer.ViewModels;

namespace SephiriaOptimizer.Views;

/// <summary>
/// SearchBox.xaml 에 대한 상호 작용 논리
/// </summary>
public partial class SearchBox : UserControl
{
    public SearchBox()
    {
        InitializeComponent();
    }
    
    private void SearchTextBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            // 엔터 입력 시 추가
            AddButton_Click(sender, e);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            // ESC 시 드롭다운 닫기
            if (DataContext is SearchViewModel vm)
            {
                vm.CloseSuggestions();
            }
            e.Handled = true;
        }
        else if (e.Key == Key.Down)
        {
            // 아래 화살표: 첫 번째 항목 선택
            if (SuggestionsListBox.Items.Count > 0)
            {
                SuggestionsListBox.SelectedIndex = 0;
                SuggestionsListBox.Focus();
                e.Handled = true;
            }
        }
    }
    
    private void AddButton_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is SearchViewModel vm)
        {
            vm.AddItem();
        }
    }
    
    private void SuggestionsListBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            // 엔터로 항목 선택
            if (DataContext is SearchViewModel vm && vm.SelectedSuggestion != null)
            {
                vm.AddItem();
            }
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            // ESC: 검색창으로 포커스 이동
            SearchTextBox.Focus();
            e.Handled = true;
        }
    }
    
    private void SuggestionsListBox_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is SearchViewModel vm && vm.SelectedSuggestion != null)
        {
            vm.AddItem();
        }
    }
}
