using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SephiriaOptimizer.Algorithms;
using SephiriaOptimizer.Models;
using SephiriaOptimizer.Services;
using SephiriaOptimizer.Utils;

namespace SephiriaOptimizer.ViewModels;

/// <summary>
/// 메인 ViewModel
/// </summary>
public partial class MainViewModel : ObservableObject
{
    private readonly IOptimizerService _optimizerService;
    private readonly SearchViewModel _searchViewModel;
    
    [ObservableProperty]
    private InventoryState _currentInventory;
    
    [ObservableProperty]
    private int _inventoryWidth = 6;
    
    [ObservableProperty]
    private int _inventoryHeight = 4;
    
    [ObservableProperty]
    private double _currentScore;
    
    [ObservableProperty]
    private string _statusMessage = "준비됨";
    
    [ObservableProperty]
    private bool _isOptimizing;
    
    [ObservableProperty]
    private string _optimizationResult = "";
    
    [ObservableProperty]
    private int _extraSlots;
    
    public ObservableCollection<InventorySlotViewModel> Slots { get; } = new();
    public SearchViewModel SearchViewModel => _searchViewModel;
    
    public MainViewModel(IOptimizerService optimizerService, SearchViewModel searchViewModel)
    {
        _optimizerService = optimizerService;
        _searchViewModel = searchViewModel;
        
        _currentInventory = new InventoryState(6, 4);
        
        // 검색 ViewModel 이벤트 구독
        _searchViewModel.ItemAdded += OnSearchItemAdded;
    }
    
    /// <summary>
    /// 데이터 초기화
    /// </summary>
    public async Task InitializeAsync()
    {
        await _searchViewModel.LoadDataAsync();
        StatusMessage = "데이터 로드 완료";
    }
    
    /// <summary>
    /// 인벤토리 크기 변경
    /// </summary>
    partial void OnExtraSlotsChanged(int value)
    {
        var (width, height) = SlotMath.CalculateInventorySize(value);
        InventoryWidth = width;
        InventoryHeight = height;
        RecreateInventory();
    }
    
    /// <summary>
    /// 인벤토리 재생성
    /// </summary>
    private void RecreateInventory()
    {
        CurrentInventory = new InventoryState(InventoryWidth, InventoryHeight);
        Slots.Clear();
        
        for (int i = 0; i < InventoryWidth * InventoryHeight; i++)
        {
            Slots.Add(new InventorySlotViewModel { Index = i, Name = "", LevelText = "", Background = "#FFFFFF" });
        }
    }
    
    /// <summary>
    /// 검색 항목 추가 이벤트 처리
    /// </summary>
    private void OnSearchItemAdded(object? sender, InventoryItemAddedEventArgs e)
    {
        // 빈 슬롯 찾기
        var emptySlot = CurrentInventory.GetEmptySlotIndices().FirstOrDefault();
        if (emptySlot >= 0)
        {
            CurrentInventory.SetItem(emptySlot, e.Item);
            UpdateSlotView(emptySlot, e.Item);
            UpdateCurrentScore();
        }
        else
        {
            StatusMessage = "빈 슬롯이 없습니다!";
        }
    }
    
    /// <summary>
    /// 슬롯 뷰 업데이트
    /// </summary>
    private void UpdateSlotView(int index, InventoryItem item)
    {
        if (index < 0 || index >= Slots.Count) return;
        
        var slotVm = Slots[index];
        
        if (item.Type == ItemType.Artifact)
        {
            var artifact = _searchViewModel.Artifacts[item.DataId];
            slotVm.Name = artifact.Name;
            slotVm.LevelText = $"LV.{item.Level}";
            slotVm.Background = artifact.IsUnique ? "#FFE0E0" : "#E0F0FF";
        }
        else if (item.Type == ItemType.Slab)
        {
            var slab = _searchViewModel.Slabs[item.DataId];
            slotVm.Name = slab.Name;
            slotVm.LevelText = "석판";
            slotVm.Background = "#E0FFE0";
        }
    }
    
    /// <summary>
    /// 현재 점수 계산
    /// </summary>
    private void UpdateCurrentScore()
    {
        if (_searchViewModel.Artifacts.Count == 0 || _searchViewModel.Slabs.Count == 0)
            return;
        
        var calculator = new InventoryScoreCalculator();
        CurrentScore = calculator.Calculate(CurrentInventory, _searchViewModel.Artifacts, _searchViewModel.Slabs);
    }
    
    /// <summary>
    /// 빠른 최적화
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanOptimize))]
    private async Task RunQuickOptimization()
    {
        await RunOptimization(OptimizationMode.Quick);
    }
    
    /// <summary>
    /// 완전 최적화
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanOptimize))]
    private async Task RunFullOptimization()
    {
        await RunOptimization(OptimizationMode.Full);
    }
    
    private bool CanOptimize() => !IsOptimizing && _searchViewModel.Artifacts.Count > 0;
    
    /// <summary>
    /// 최적화 실행
    /// </summary>
    private async Task RunOptimization(OptimizationMode mode)
    {
        IsOptimizing = true;
        StatusMessage = $"{(mode == OptimizationMode.Quick ? "빠른" : "완전")} 최적화 실행 중...";
        OptimizationResult = "";
        
        try
        {
            var progress = new Progress<string>(msg => StatusMessage = msg);
            
            var result = await _optimizerService.OptimizeAsync(
                CurrentInventory,
                _searchViewModel.Artifacts,
                _searchViewModel.Slabs,
                mode,
                progress
            );
            
            // 결과 적용
            ApplyOptimizationResult(result);
            
            OptimizationResult = $"최고점: {result.BestScore:F2}\n시간: {result.ElapsedTime.TotalSeconds:F1}초\n세대: {result.Generations}\n평가: {result.EvaluatedCount}";
            StatusMessage = "최적화 완료!";
        }
        catch (OperationCanceledException)
        {
            StatusMessage = "최적화 취소됨";
        }
        catch (Exception ex)
        {
            StatusMessage = $"오류: {ex.Message}";
        }
        finally
        {
            IsOptimizing = false;
        }
    }
    
    /// <summary>
    /// 최적화 결과 적용
    /// </summary>
    private void ApplyOptimizationResult(OptimizationResult result)
    {
        CurrentInventory = result.BestState.Clone();
        Slots.Clear();
        
        for (int i = 0; i < CurrentInventory.Slots.Length; i++)
        {
            var item = CurrentInventory.Slots[i];
            var slotVm = new InventorySlotViewModel { Index = i };
            
            if (item != null && item.Type != ItemType.None)
            {
                UpdateSlotView(i, item);
                Slots.Add(slotVm);
            }
            else
            {
                slotVm.Name = "";
                slotVm.LevelText = "";
                slotVm.Background = "#FFFFFF";
                Slots.Add(slotVm);
            }
        }
        
        UpdateCurrentScore();
    }
}

/// <summary>
/// 인벤토리 슬롯 ViewModel
/// </summary>
public partial class InventorySlotViewModel : ObservableObject
{
    [ObservableProperty]
    private int _index;
    
    [ObservableProperty]
    private string _name = "";
    
    [ObservableProperty]
    private string _levelText = "";
    
    [ObservableProperty]
    private string _background = "#FFFFFF";
}
