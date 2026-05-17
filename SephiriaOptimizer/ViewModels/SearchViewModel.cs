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
    private readonly SearchCompleter _completer;
    private readonly IDataLoader _dataLoader;
    private readonly IDialogService _dialogService;
    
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
    /// 선택 가능한 콤보 목록 (하얀 종이, 캘세더니 열쇠용)
    /// </summary>
    [ObservableProperty]
    private List<string> _comboOptions = new()
    {
        "견고", "잉걸불", "빙하", "마법공학", "수호", "정밀", "동료",
        "아카데미", "태양검", "원소", "그림자", "바람노래", "신비",
        "호수", "먹구름", "행성", "얼음무구", "저주"
    };
    
    /// <summary>
    /// 현재 선택된 콤보 (드롭다운용)
    /// </summary>
    [ObservableProperty]
    private string? _selectedCombo;
    
    /// <summary>
    /// SearchCompleter 접근용 (SearchBox 에서 사용)
    /// </summary>
    public SearchCompleter SearchCompleter => _completer;
    
    /// <summary>
    /// 항목 추가 이벤트
    /// </summary>
    public event EventHandler<InventoryItemAddedEventArgs>? ItemAdded;
    
    public SearchViewModel(IDataLoader dataLoader, SearchCompleter completer, IDialogService dialogService)
    {
        _dataLoader = dataLoader;
        _completer = completer;
        _dialogService = dialogService;
    }
    
    /// <summary>
    /// 데이터 로드 및 인덱스 구축
    /// </summary>
    public async Task LoadDataAsync()
    {
        // 실행 파일 기준 경로로 변경
        var basePath = AppDomain.CurrentDomain.BaseDirectory;
        var artifactsPath = Path.Combine(basePath, "아티펙트_데이터.csv");
        var slabsPath = Path.Combine(basePath, "석판_데이터.csv");
        
        // 파일 존재 확인
        if (!File.Exists(artifactsPath))
        {
            _dialogService.ShowError(
                $"아티팩트 데이터를 찾을 수 없습니다:\n{artifactsPath}\n\n" +
                $"실행 파일과 같은 폴더에 '아티펙트_데이터.csv'가 있어야 합니다.");
            return;
        }
        
        if (!File.Exists(slabsPath))
        {
            _dialogService.ShowError(
                $"석판 데이터를 찾을 수 없습니다:\n{slabsPath}\n\n" +
                $"실행 파일과 같은 폴더에 '석판_데이터.csv'가 있어야 합니다.");
            return;
        }
        
        Artifacts = await _dataLoader.LoadArtifactsAsync(artifactsPath);
        Slabs = await _dataLoader.LoadSlabsAsync(slabsPath);
        
        // 인덱스 구축
        _completer.BuildArtifactIndex(Artifacts);
        _completer.BuildSlabIndex(Slabs);
        
        _dialogService.ShowInfo($"데이터 로드 완료:\n아티팩트 {Artifacts.Count}개\n석판 {Slabs.Count}개");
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
        Suggestions.Clear();
        
        if (string.IsNullOrEmpty(prefix))
        {
            SuggestionsVisibility = Visibility.Collapsed;
            return;
        }
        
        var results = _completer.GetSuggestions(
            prefix, 
            IncludeArtifacts, 
            IncludeSlabs,
            maxResults: 10
        );
        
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
    /// 선택된 항목 추가 (Command 바인딩용)
    /// </summary>
    [RelayCommand]
    public void AddItem()
    {
        if (SelectedSuggestion != null)
        {
            AddItemFromData(SelectedSuggestion.Data);
        }
        else if (!string.IsNullOrEmpty(SearchText))
        {
            // 선택 없이 텍스트로 직접 찾기
            var exact = _completer.FindExact(SearchText);
            if (exact != null)
                AddItemFromData(exact);
        }
        
        // 검색창 초기화
        SearchText = string.Empty;
        SuggestionsVisibility = Visibility.Collapsed;
        Suggestions.Clear();
    }
    
    /// <summary>
    /// 데이터에서 직접 항목 추가
    /// </summary>
    public void AddItemFromData(object data, string? combo = null)
    {
        InventoryItem? item = null;
        
        if (data is Artifact artifact)
        {
            // 하얀 종이나 캘세더니 열쇠가 아니면 콤보 무시
            var userCombo = (artifact.IsWhitePaper || artifact.IsCaldrayKey) ? combo : null;
            
            item = new InventoryItem(
                Type: ItemType.Artifact,
                DataId: artifact.Id,
                BaseLevel: 0,
                Rotation: 0,
                UserCombo: userCombo
            );
        }
        else if (data is Slab slab)
        {
            item = new InventoryItem(
                Type: ItemType.Slab,
                DataId: Slabs.IndexOf(slab),
                BaseLevel: 0,
                Rotation: 0
            );
        }
        
        if (item != null)
        {
            ItemAdded?.Invoke(this, new InventoryItemAddedEventArgs(item));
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
    public string? Combo { get; }
    
    public InventoryItemAddedEventArgs(InventoryItem item, string? combo = null)
    {
        Item = item;
        Combo = combo;
    }
}
