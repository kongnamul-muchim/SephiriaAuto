using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using SephiriaOptimizer.ViewModels;

namespace SephiriaOptimizer.Views;

public partial class SearchBox : UserControl
{
    private SearchViewModel? _searchViewModel;
    private MainViewModel? _mainViewModel;

    public SearchBox()
    {
        InitializeComponent();
        SearchTextBox.KeyDown += SearchTextBox_KeyDown;
        SuggestionsListBox.MouseDoubleClick += SuggestionsListBox_MouseDoubleClick;

        // 우클릭 메뉴 설정
        var menu = new ContextMenu();
        var removeItem = new MenuItem { Header = "아이템 제거 (우클릭)" };
        removeItem.Click += (s, e) => RemoveSelectedItem();
        menu.Items.Add(removeItem);
        SuggestionsListBox.ContextMenu = menu;
    }

    public void SetViewModels(SearchViewModel searchVm, MainViewModel mainVm)
    {
        _searchViewModel = searchVm;
        _mainViewModel = mainVm;
        DataContext = searchVm; // SearchBox 내부 바인딩을 SearchViewModel에 연결

        // SearchViewModel 의 ItemAdded 이벤트 구독 → 아이템 풀에 추가
        searchVm.ItemAdded += (s, e) =>
        {
            _mainViewModel?.AddItemToPool(e.Item);
        };
    }

    private void SearchTextBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (_searchViewModel == null) return;

        if (e.Key == Key.Enter)
        {
            if (_searchViewModel.AddItemCommand.CanExecute(null))
                _searchViewModel.AddItemCommand.Execute(null);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            _searchViewModel.CloseSuggestions();
            e.Handled = true;
        }
        else if (e.Key == Key.Down && _searchViewModel.Suggestions.Count > 0)
        {
            int idx = _searchViewModel.Suggestions.IndexOf(_searchViewModel.SelectedSuggestion!);
            if (idx < _searchViewModel.Suggestions.Count - 1)
                _searchViewModel.SelectedSuggestion = _searchViewModel.Suggestions[idx + 1];
            e.Handled = true;
        }
        else if (e.Key == Key.Up && _searchViewModel.Suggestions.Count > 0)
        {
            int idx = _searchViewModel.Suggestions.IndexOf(_searchViewModel.SelectedSuggestion!);
            if (idx > 0)
                _searchViewModel.SelectedSuggestion = _searchViewModel.Suggestions[idx - 1];
            e.Handled = true;
        }
    }

    private void SuggestionsListBox_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (_searchViewModel == null) return;
        if (_searchViewModel.AddItemCommand.CanExecute(null))
            _searchViewModel.AddItemCommand.Execute(null);
    }

    private void RemoveSelectedItem()
    {
        // TODO: 아이템 제거 기능 구현
    }
}
