using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using SephiriaOptimizer.Models;
using SephiriaOptimizer.Utils;
using SephiriaOptimizer.ViewModels;

namespace SephiriaOptimizer.Views;

public partial class SearchBox : UserControl
{
    private SearchViewModel? _searchViewModel;
    private MainViewModel? _mainViewModel;
    private string _lastSearchText = "";
    
    public SearchBox()
    {
        InitializeComponent();
        SearchTextBox.TextChanged += SearchTextBox_TextChanged;
        SearchTextBox.KeyDown += SearchTextBox_KeyDown;
        SuggestionsListBox.SelectionChanged += SuggestionsListBox_SelectionChanged;
        
        // 우클릭 메뉴 설정
        var menu = new System.Windows.Controls.ContextMenu();
        var removeItem = new System.Windows.Controls.MenuItem { Header = "아이템 제거 (우클릭)" };
        removeItem.Click += (s, e) => RemoveSelectedItem();
        menu.Items.Add(removeItem);
        SuggestionsListBox.ContextMenu = menu;
    }
    
    public void SetViewModels(SearchViewModel searchVm, MainViewModel mainVm)
    {
        _searchViewModel = searchVm;
        _mainViewModel = mainVm;
        
        // SearchViewModel 의 ItemAdded 이벤트 구독 → 아이템 풀에 추가
        searchVm.ItemAdded += (s, e) => {
            _mainViewModel?.AddItemToPool(e.Item);
        };
    }
    
    private void SearchTextBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_searchViewModel == null) return;
        
        var text = SearchTextBox.Text;
        if (string.IsNullOrEmpty(text) || text == _lastSearchText)
        {
            if (string.IsNullOrEmpty(text))
                SuggestionsListBox.Visibility = Visibility.Collapsed;
            return;
        }
        
        _lastSearchText = text;
        
        // 직접 검색 수행
        var results = _searchViewModel.SearchCompleter.GetSuggestions(text, _searchViewModel.IncludeArtifacts, _searchViewModel.IncludeSlabs, 10);
        
        SuggestionsListBox.Items.Clear();
        foreach (var result in results)
        {
            SuggestionsListBox.Items.Add(result);
        }
        
        if (SuggestionsListBox.Items.Count > 0)
        {
            SuggestionsListBox.Visibility = Visibility.Visible;
            SuggestionsListBox.SelectedIndex = 0;
        }
        else
        {
            SuggestionsListBox.Visibility = Visibility.Collapsed;
        }
    }
    
    private void SearchTextBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (_searchViewModel == null) return;
        
        if (e.Key == Key.Enter)
        {
            TryAddItem();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            SuggestionsListBox.Visibility = Visibility.Collapsed;
            e.Handled = true;
        }
        else if (e.Key == Key.Down && SuggestionsListBox.Items.Count > 0)
        {
            if (SuggestionsListBox.SelectedIndex < SuggestionsListBox.Items.Count - 1)
                SuggestionsListBox.SelectedIndex++;
            e.Handled = true;
        }
        else if (e.Key == Key.Up && SuggestionsListBox.Items.Count > 0)
        {
            if (SuggestionsListBox.SelectedIndex > 0)
                SuggestionsListBox.SelectedIndex--;
            e.Handled = true;
        }
    }
    
    private void SuggestionsListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (SuggestionsListBox.SelectedItem is SearchResult result)
        {
            _searchViewModel.SelectedSuggestion = result;
        }
    }
    
    private void AddButton_Click(object sender, RoutedEventArgs e)
    {
        TryAddItem();
    }
    
    private void TryAddItem()
    {
        if (_searchViewModel == null) return;
        
        object? data = null;
        
        // 선택된 항목이 있으면
        if (SuggestionsListBox.SelectedItem is SearchResult selected)
        {
            data = selected.Data;
        }
        else if (!string.IsNullOrEmpty(SearchTextBox.Text))
        {
            // 정확한 이름으로 찾기
            data = _searchViewModel.SearchCompleter.FindExact(SearchTextBox.Text);
        }
        
        if (data != null)
        {
            _searchViewModel.AddItemFromData(data);
            SearchTextBox.Text = "";
            SuggestionsListBox.Items.Clear();
            SuggestionsListBox.Visibility = Visibility.Collapsed;
        }
    }
    
    private void SuggestionsListBox_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (SuggestionsListBox.SelectedItem is SearchResult result)
        {
            _searchViewModel?.AddItemFromData(result.Data);
            SearchTextBox.Text = "";
            SuggestionsListBox.Items.Clear();
            SuggestionsListBox.Visibility = Visibility.Collapsed;
        }
    }
    
    private void RemoveSelectedItem()
    {
        // TODO: 아이템 제거 기능 구현
        if (SuggestionsListBox.Items.Count == 0)
            SuggestionsListBox.Visibility = System.Windows.Visibility.Collapsed;
    }
}
