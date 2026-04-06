using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SephiriaOptimizer.Models;
using SephiriaOptimizer.Utils;
using SephiriaOptimizer.Services;

namespace SephiriaOptimizer.ViewModels;

/// <summary>
/// 검색 ViewModel
/// </summary>
public partial class SearchViewModel : ObservableObject
{
    private readonly SearchCompleter _completer = new();
    private readonly IDataLoader _dataLoader;
    
    [ObservableProperty]
    private string _searchText = string.Empty;
    
    [ObservableProperty]
    private ObservableCollection<SearchResult> _suggestions = new();
    
    [ObservableProperty]
    private SearchResult? _selectedSuggestion;
    
    [ObservableProperty]
    private bool _includeArtifacts = true;
    
    [ObservableProperty]
    private bool _includeSlabs = true;
    
    [ObservableProperty]
    private Visibility _suggestionsVisibility = Visibility.Collapsed;
    
    [ObservableProperty]
    private List<Artifact> _artifacts = new();
    
    [ObservableProperty]
    private List<Slab> _slabs = new();
    
    /// <summary>
    /// 항목 추가 이벤트
    /// </summary>
    public event EventHandler<InventoryItemAddedEventArgs>? ItemAdded;
    
    public SearchViewModel(IDataLoader dataLoader)
    {
        _dataLoader = dataLoader;
    }
    
    /// <summary>
    /// 데이터 로드 및 인덱스 구축
    /// </summary>
    public async Task LoadDataAsync()
    {
        var basePath = @"C:\Users\user\OneDrive\Desktop\SephiriaAuto";
        var artifactsPath = Path.Combine(basePath, "아티펙트_데이터.csv");
        var slabsPath = Path.Combine(basePath, "석판_데이터.csv");
        
        Artifacts = await _dataLoader.LoadArtifactsAsync(artifactsPath);
        Slabs = await _dataLoader.LoadSlabsAsync(slabsPath);
        
        // 인덱스 구축
        _completer.BuildArtifactIndex(Artifacts);
        _completer.BuildSlabIndex(Slabs);
    }
    
    partial void OnSearchTextChanged(string value)
    {
        UpdateSuggestions(value);
    }
    
    partial void OnIncludeArtifactsChanged(bool value)
    {
        UpdateSuggestions(SearchText);
    }
    
    partial void OnIncludeSlabsChanged(bool value)
    {
        UpdateSuggestions(SearchText);
    }
    
    /// <summary>
    /// 자동완성 제안 업데이트
    /// </summary>
    private void UpdateSuggestions(string prefix)
    {
        if (string.IsNullOrEmpty(prefix) || prefix.Length < 1)
        {
            SuggestionsVisibility = Visibility.Collapsed;
            Suggestions.Clear();
            return;
        }
        
        var results = _completer.GetSuggestions(
            prefix, 
            IncludeArtifacts, 
            IncludeSlabs,
            maxResults: 10
        );
        
        Suggestions.Clear();
        foreach (var result in results)
        {
            Suggestions.Add(result);
        }
        
        SuggestionsVisibility = Suggestions.Count > 0 
            ? Visibility.Visible 
            : Visibility.Collapsed;
        
        if (Suggestions.Count > 0)
            SelectedSuggestion = Suggestions[0];
    }
    
    /// <summary>
    /// 선택된 항목 추가
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanAddItem))]
    private void AddSelectedItem()
    {
        if (SelectedSuggestion == null)
            return;
        
        // 데이터 타입에 따라 InventoryItem 생성
        InventoryItem? item = null;
        
        if (SelectedSuggestion.Data is Artifact artifact)
        {
            item = new InventoryItem(
                Type: ItemType.Artifact,
                DataId: artifact.Id,
                Level: 0,  // 기본 레벨 0
                Rotation: 0
            );
        }
        else if (SelectedSuggestion.Data is Slab slab)
        {
            item = new InventoryItem(
                Type: ItemType.Slab,
                DataId: Slabs.IndexOf(slab),
                Level: 0,
                Rotation: 0
            );
        }
        
        if (item != null)
        {
            ItemAdded?.Invoke(this, new InventoryItemAddedEventArgs(item));
        }
        
        // 검색창 초기화
        SearchText = string.Empty;
        SuggestionsVisibility = Visibility.Collapsed;
        Suggestions.Clear();
    }
    
    private bool CanAddItem() => SelectedSuggestion != null;
    
    /// <summary>
    /// 선택된 항목 추가 (public)
    /// </summary>
    public void AddItem()
    {
        if (CanAddItem())
        {
            AddSelectedItemCommand.Execute(null);
        }
    }
    
    /// <summary>
    /// 드롭다운 닫기
    /// </summary>
    public void CloseSuggestions()
    {
        SuggestionsVisibility = Visibility.Collapsed;
        Suggestions.Clear();
    }
}

/// <summary>
/// 인벤토리 항목 추가 이벤트 인자
/// </summary>
public class InventoryItemAddedEventArgs : EventArgs
{
    public InventoryItem Item { get; }
    
    public InventoryItemAddedEventArgs(InventoryItem item)
    {
        Item = item;
    }
}
