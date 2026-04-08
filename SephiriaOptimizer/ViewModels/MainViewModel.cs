using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SephiriaOptimizer.Algorithms;
using SephiriaOptimizer.Models;
using SephiriaOptimizer.Services;
using SephiriaOptimizer.Utils;

namespace SephiriaOptimizer.ViewModels;

/// <summary>
/// 메인 ViewModel (MVVM - ViewModel 역할)
/// </summary>
public partial class MainViewModel : ObservableObject
{
    private readonly IOptimizerService _optimizerService;
    private readonly IScoreCalculator _scoreCalculator;
    private readonly SearchViewModel _searchViewModel;
    
    [ObservableProperty]
    private InventoryState _currentInventory;
    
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
    
    /// <summary>
    /// 아이템 개수 텍스트 (UI 바인딩용)
    /// </summary>
    public string ItemCountText => $"총 아이템: {ItemPool.Count} 개 (석판: {ItemPool.Count(e => e.Item.Type == ItemType.Slab)} 개)";
    
    /// <summary>
    /// 슬롯 수 텍스트 (UI 바인딩용)
    /// </summary>
    public string SlotCountText => $"{24 + ExtraSlots} 칸";
    
    /// <summary>
    /// 인벤토리 슬롯 목록 (UI 바인딩용)
    /// </summary>
    public ObservableCollection<InventorySlotViewModel> InventorySlots { get; } = new();
    
    /// <summary>
    /// 아이템 풀 (검색으로 추가된 아이템들, 아직 인벤토리에 배치되지 않음)
    /// </summary>
    public ObservableCollection<ItemPoolEntry> ItemPool { get; } = new();
    
    /// <summary>
    /// 다음 아이템 고유 ID
    /// </summary>
    private int _nextItemId = 1;
    
    public SearchViewModel SearchViewModel => _searchViewModel;
    
    
    private void Log(string message)
    {
        try
        {
            var logPath = System.IO.Path.Combine(
                AppDomain.CurrentDomain.BaseDirectory,
                "debug.log");
            System.IO.File.AppendAllText(logPath, $"[{System.DateTime.Now:HH:mm:ss}] {message}\n");
        }
        catch { }
    }

    public MainViewModel(IOptimizerService optimizerService, IScoreCalculator scoreCalculator, SearchViewModel searchViewModel)
    {
        _optimizerService = optimizerService;
        _scoreCalculator = scoreCalculator;
        _searchViewModel = searchViewModel;
        _currentInventory = new InventoryState(6, 4);
        Log($"ViewModel 생성됨");
        
        // 생성자에서 바로 초기화 (UI 렌더링 전에)
        InitializeSlots(24);
        Log($"InitializeSlots(24) 호출 완료 - 현재 슬롯 수: {InventorySlots.Count}");
    }
    
    /// <summary>
    /// 초기화
    /// </summary>
    public async Task InitializeAsync()
    {
        await _searchViewModel.LoadDataAsync();
        StatusMessage = "데이터 로드 완료";
        
        // 디버그 출력
        System.Diagnostics.Debug.WriteLine($"InitializeAsync 완료 - InventorySlots: {InventorySlots.Count}개");
    }
    
    /// <summary>
    /// 인벤토리 슬롯 초기화 (기존 슬롯 재사용)
    /// </summary>
    public void InitializeSlots(int count)
    {
        // 6열 기준으로 그리드 칸수 계산
        int cols = 6;
        int rows = (count + cols - 1) / cols;  // 올림 나눗셈
        int gridSlots = cols * rows;  // 실제 그리드 칸수
        
        // 기존 슬롯 재사용 - Clear/Add 대신 내용만 초기화
        if (InventorySlots.Count == gridSlots)
        {
            // 같은 크기면 내용만 초기화
            for (int i = 0; i < gridSlots; i++)
            {
                InventorySlots[i].Name = "";
                InventorySlots[i].LevelText = "";
                InventorySlots[i].Background = "#FFFFFF";
                InventorySlots[i].IsEnabled = i < count;
            }
        }
        else
        {
            // 크기가 다르면 필요한 만큼만 조정
            while (InventorySlots.Count > gridSlots)
            {
                InventorySlots.RemoveAt(InventorySlots.Count - 1);
            }
            while (InventorySlots.Count < gridSlots)
            {
                InventorySlots.Add(new InventorySlotViewModel());
            }
            
            // 활성화 상태 설정
            for (int i = 0; i < gridSlots; i++)
            {
                InventorySlots[i].IsEnabled = i < count;
            }
        }
    }
    
    /// <summary>
    /// 인벤토리 슬롯 크기 조정 (효율적인 방식)
    /// </summary>
    public void ResizeSlots(int totalSlots)
    {
        // 항상 6열 기준으로 행 계산
        int cols = 6;
        int rows = (totalSlots + cols - 1) / cols;  // 올림 나눗셈
        int gridSlots = cols * rows;  // 실제 그리드 칸수 (예: 25 → 30)
        
        if (InventorySlots.Count == gridSlots)
        {
            // 크기가 같으면 활성화 상태만 업데이트
            for (int i = 0; i < gridSlots; i++)
            {
                InventorySlots[i].IsEnabled = i < totalSlots;
            }
            return;
        }
        
        // 초과 슬롯 제거
        if (InventorySlots.Count > gridSlots)
        {
            for (int i = InventorySlots.Count - 1; i >= gridSlots; i--)
            {
                InventorySlots.RemoveAt(i);
            }
        }
        // 필요 슬롯 추가
        else if (InventorySlots.Count < gridSlots)
        {
            for (int i = InventorySlots.Count; i < gridSlots; i++)
            {
                InventorySlots.Add(new InventorySlotViewModel());
            }
        }
        
        // 활성화 상태 설정
        for (int i = 0; i < gridSlots; i++)
        {
            InventorySlots[i].IsEnabled = i < totalSlots;
        }
    }
    
    partial void OnExtraSlotsChanged(int value)
    {
        // 슬롯 크기 조정
        int totalSlots = 24 + value;
        ResizeSlots(totalSlots);
        OnPropertyChanged(nameof(SlotCountText));  // 슬롯 수 텍스트 업데이트
    }
    
    /// <summary>
/// 아이템 추가 (아이템 풀에 추가)
/// </summary>
    public void AddItemToPool(InventoryItem item)
    {
        AddItemToPool(item, false);
    }
    
    /// <summary>
    /// 아이템 추가 (아이템 풀에 추가)
    /// </summary>
    public void AddItemToPool(InventoryItem item, bool isPriority)
    {
        // 고유 ID 부여
        var entry = new ItemPoolEntry(
            ItemId: _nextItemId++,
            Item: item,
            DisplayName: GetItemDisplayName(item),
            IsPriority: isPriority
        );
        
        ItemPool.Add(entry);
        OnPropertyChanged(nameof(ItemCountText));
        StatusMessage = $"아이템 추가됨: {entry.DisplayName}";
    }
    
    /// <summary>
    /// 아티펙트 레벨 올리기
    /// </summary>
    public void IncreaseLevel(int itemId)
    {
        var entry = ItemPool.FirstOrDefault(e => e.ItemId == itemId);
        if (entry == null) return;
        if (entry.Item.Type != ItemType.Artifact) return;
        
        // 최대 레벨 확인
        if (entry.Item.DataId >= 0 && entry.Item.DataId < _searchViewModel.Artifacts.Count)
        {
            var artifact = _searchViewModel.Artifacts[entry.Item.DataId];
            if (entry.Item.BaseLevel >= artifact.MaxLevel) return;
        }
        
        // 레벨 증가
        var newItem = entry.Item with { BaseLevel = entry.Item.BaseLevel + 1 };
        var newEntry = entry with { Item = newItem, DisplayName = GetItemDisplayName(newItem) };
        
        int index = ItemPool.IndexOf(entry);
        ItemPool[index] = newEntry;
    }
    
    /// <summary>
    /// 아티펙트 레벨 내리기
    /// </summary>
    public void DecreaseLevel(int itemId)
    {
        var entry = ItemPool.FirstOrDefault(e => e.ItemId == itemId);
        if (entry == null) return;
        if (entry.Item.Type != ItemType.Artifact) return;
        if (entry.Item.BaseLevel <= 0) return;
        
        // 레벨 감소
        var newItem = entry.Item with { BaseLevel = entry.Item.BaseLevel - 1 };
        var newEntry = entry with { Item = newItem, DisplayName = GetItemDisplayName(newItem) };
        
        int index = ItemPool.IndexOf(entry);
        ItemPool[index] = newEntry;
    }
    
    /// <summary>
    /// 우선 강화 토글
    /// </summary>
    public void TogglePriority(int itemId)
    {
        var entry = ItemPool.FirstOrDefault(e => e.ItemId == itemId);
        if (entry == null) return;
        if (entry.Item.Type != ItemType.Artifact) return;
        
        var newEntry = entry with { IsPriority = !entry.IsPriority };
        
        int index = ItemPool.IndexOf(entry);
        ItemPool[index] = newEntry;
        
        StatusMessage = newEntry.IsPriority ? $"우선 강화 활성화: {entry.DisplayName}" : $"우선 강화 해제: {entry.DisplayName}";
    }
    
    /// <summary>
    /// 아이템 풀에서 제거
    /// </summary>
    public void RemoveItemFromPool(int itemId)
    {
        var entry = ItemPool.FirstOrDefault(e => e.ItemId == itemId);
        if (entry != null)
        {
            ItemPool.Remove(entry);
            OnPropertyChanged(nameof(ItemCountText));
        }
    }
    
    /// <summary>
    /// 아이템 표시 이름 가져오기
    /// </summary>
    private string GetItemDisplayName(InventoryItem item)
    {
        if (item.Type == ItemType.Artifact && item.DataId >= 0 && item.DataId < _searchViewModel.Artifacts.Count)
        {
            var artifact = _searchViewModel.Artifacts[item.DataId];
            return $"{artifact.Name} (LV.{item.BaseLevel})";
        }
        else if (item.Type == ItemType.Slab && item.DataId >= 0 && item.DataId < _searchViewModel.Slabs.Count)
        {
            var slab = _searchViewModel.Slabs[item.DataId];
            return $"{slab.Name} (석판)";
        }
        return "알 수 없음";
    }
    
    /// <summary>
    /// 아이템 추가 (레거시 - 인벤토리에 직접 추가)
    /// </summary>
    public void AddItemToInventory(InventoryItem item)
    {
        var emptySlot = CurrentInventory.GetEmptySlotIndices().FirstOrDefault();
        if (emptySlot >= 0)
        {
            CurrentInventory.SetItem(emptySlot, item);
            
            // InventorySlots 도 업데이트
            if (emptySlot < InventorySlots.Count)
            {
                var slotVm = InventorySlots[emptySlot];
                if (item.Type == ItemType.Artifact)
                {
                    if (item.DataId >= 0 && item.DataId < _searchViewModel.Artifacts.Count)
                    {
                        var artifact = _searchViewModel.Artifacts[item.DataId];
                        slotVm.Name = artifact.Name;
                        slotVm.LevelText = "LV." + item.BaseLevel;
                        slotVm.Background = artifact.IsUnique ? "#FFE0E0" : "#E0F0FF";
                    }
                }
                else if (item.Type == ItemType.Slab)
                {
                    if (item.DataId >= 0 && item.DataId < _searchViewModel.Slabs.Count)
                    {
                        var slab = _searchViewModel.Slabs[item.DataId];
                        slotVm.Name = slab.Name;
                        slotVm.LevelText = "석판";
                        slotVm.Background = "#E0FFE0";
                    }
                }
            }
            
            UpdateCurrentScore();
        }
    }
    
    /// <summary>
    /// 현재 점수 계산
    /// </summary>
    public void UpdateCurrentScore()
    {
        if (_searchViewModel.Artifacts.Count == 0 || _searchViewModel.Slabs.Count == 0)
            return;
        CurrentScore = _scoreCalculator.Calculate(CurrentInventory, _searchViewModel.Artifacts, _searchViewModel.Slabs);
        OnPropertyChanged(nameof(ItemCountText));  // 아이템 개수 업데이트
    }
    
    /// <summary>
    /// 인벤토리 슬롯 업데이트 (최적화 결과) - 석판 효과 반영
    /// </summary>
    public void UpdateInventorySlots(InventoryState state)
    {
        // 사용자 설정 칸수 기준으로 그리드 크기 조정 (state.Slots.Length가 더 클 수 있음)
        int userSlots = 24 + ExtraSlots;
        int cols = 6;
        int rows = (state.Slots.Length + cols - 1) / cols;  // state 기준으로 행 계산
        int gridSlots = cols * rows;
        
        // 그리드 크기 조정
        if (InventorySlots.Count != gridSlots)
        {
            while (InventorySlots.Count > gridSlots)
            {
                InventorySlots.RemoveAt(InventorySlots.Count - 1);
            }
            while (InventorySlots.Count < gridSlots)
            {
                InventorySlots.Add(new InventorySlotViewModel());
            }
        }
        
        // 석판 효과를 반영한 ModifiedLevel 계산
        var modifiedLevels = CalculateModifiedLevels(state);
        
        // 각 슬롯 업데이트
        for (int i = 0; i < gridSlots; i++)
        {
            var slotVm = InventorySlots[i];
            
            // 사용자 설정 칸수를 초과하면 비활성화
            if (i >= userSlots)
            {
                slotVm.Name = "";
                slotVm.LevelText = "";
                slotVm.Background = "#CCCCCC";
                slotVm.IsEnabled = false;
                continue;
            }
            
            slotVm.IsEnabled = true;
            
            if (i < state.Slots.Length)
            {
                var item = state.Slots[i];
                
                if (item != null && item.Type != ItemType.None)
                {
                    if (item.Type == ItemType.Artifact)
                    {
                        if (item.DataId >= 0 && item.DataId < _searchViewModel.Artifacts.Count)
                        {
                            var artifact = _searchViewModel.Artifacts[item.DataId];
                            slotVm.Name = artifact.Name;
                            
                            // 석판 효과 반영한 레벨 표시
                            int modifiedLevel = modifiedLevels.GetValueOrDefault(i, item.BaseLevel);
                            if (modifiedLevel != item.BaseLevel)
                            {
                                int delta = modifiedLevel - item.BaseLevel;
                                slotVm.LevelText = $"LV.{modifiedLevel} ({(delta > 0 ? "+" : "")}{delta})";
                                slotVm.Background = "#E0FF80"; // 석판 효과 받음 - 노란빛
                            }
                            else
                            {
                                slotVm.LevelText = "LV." + item.BaseLevel;
                                slotVm.Background = artifact.IsUnique ? "#FFE0E0" : "#E0F0FF";
                            }
                        }
                    }
                    else if (item.Type == ItemType.Slab)
                    {
                        if (item.DataId >= 0 && item.DataId < _searchViewModel.Slabs.Count)
                        {
                            var slab = _searchViewModel.Slabs[item.DataId];
                            slotVm.Name = slab.Name;
                            slotVm.LevelText = "석판";
                            slotVm.Background = "#E0FFE0";
                        }
                    }
                }
                else
                {
                    slotVm.Name = "";
                    slotVm.LevelText = "";
                    slotVm.Background = "#FFFFFF";
                }
            }
            else
            {
                slotVm.Name = "";
                slotVm.LevelText = "";
                slotVm.Background = "#FFFFFF";
            }
        }
    }
    
    /// <summary>
    /// 석판 효과를 반영한 각 슬롯의 ModifiedLevel 계산
    /// </summary>
    private Dictionary<int, int> CalculateModifiedLevels(InventoryState state)
    {
        var result = new Dictionary<int, int>();
        
        // 초기화: 모든 아티팩트 슬롯의 레벨을 BaseLevel로 설정
        foreach (var index in state.GetArtifactSlotIndices())
        {
            var item = state.Slots[index];
            if (item != null)
            {
                result[index] = item.BaseLevel;
            }
        }
        
        // 석판 효과 적용
        foreach (var slotIdx in state.SlabSlotIndices)
        {
            var slabInventoryItem = state.Slots[slotIdx];
            if (slabInventoryItem == null) continue;
            
            if (slabInventoryItem.DataId < 0 || slabInventoryItem.DataId >= _searchViewModel.Slabs.Count)
                continue;
            
            var slabData = _searchViewModel.Slabs[slabInventoryItem.DataId];
            
            // 활성화 조건 확인
            if (!state.CheckSlabActivation(slotIdx, slabData))
                continue;
            
            // 석판 효과 적용
            foreach (var effect in slabData.EffectMap)
            {
                if (effect.IsIgnore) continue;
                
                var targetIndices = GetTargetSlotIndices(slotIdx, effect, state);
                foreach (var targetIndex in targetIndices)
                {
                    if (!result.ContainsKey(targetIndex)) continue;
                    
                    var artifact = _searchViewModel.Artifacts[result[targetIndex]];
                    // DataId가 아니라 슬롯의 아이템 DataId를 써야 함
                    var targetItem = state.Slots[targetIndex];
                    if (targetItem == null || targetItem.Type != ItemType.Artifact) continue;
                    
                    var targetArtifact = _searchViewModel.Artifacts[targetItem.DataId];
                    int newLevel = Math.Clamp(result[targetIndex] + effect.Modifier, 0, targetArtifact.MaxLevel);
                    result[targetIndex] = newLevel;
                }
            }
        }
        
        return result;
    }
    
    /// <summary>
    /// 석판 효과의 대상 슬롯 인덱스들 반환 (UI 표시용)
    /// </summary>
    private static IEnumerable<int> GetTargetSlotIndices(int slotIdx, SlabEffect effect, InventoryState inventory)
    {
        if (effect.OffsetCol == SlabEffectCoords.AllColumn && effect.OffsetRow == 0)
        {
            var (col, _) = SlotMath.ToCoord(slotIdx, inventory.Width);
            foreach (var idx in SlotMath.GetColumnIndices(col, inventory.Width, inventory.Height))
                yield return idx;
            yield break;
        }
        
        if (effect.OffsetCol == 0 && effect.OffsetRow == SlabEffectCoords.AllRow)
        {
            var (_, row) = SlotMath.ToCoord(slotIdx, inventory.Width);
            foreach (var idx in SlotMath.GetRowIndices(row, inventory.Width))
                yield return idx;
            yield break;
        }
        
        if (effect.OffsetCol == SlabEffectCoords.SpecialRowBase)
        {
            if (effect.OffsetRow == 0)
            {
                foreach (var idx in SlotMath.GetRowIndices(0, inventory.Width))
                    yield return idx;
                yield break;
            }
            else if (effect.OffsetRow == 1)
            {
                foreach (var idx in SlotMath.GetRowIndices(inventory.Height - 1, inventory.Width))
                    yield return idx;
                yield break;
            }
        }
        
        if (effect.OffsetCol == SlabEffectCoords.Diagonal)
        {
            foreach (var idx in SlotMath.GetDiagonalSlashIndices(slotIdx, inventory.Width, inventory.Height))
                yield return idx;
            yield break;
        }
        
        int targetIndex = SlotMath.ApplyOffset(slotIdx, effect.OffsetCol, effect.OffsetRow, inventory.Width, inventory.Height);
        if (targetIndex >= 0)
            yield return targetIndex;
    }
    
    /// <summary>
    /// 빠른 최적화 (Command)
    /// </summary>
    [RelayCommand]
    private async Task RunQuickOptimization()
    {
        await RunOptimization(OptimizationMode.Quick);
    }
    
    /// <summary>
    /// 완전 최적화
    /// </summary>
    public async Task RunFullOptimization()
    {
        await RunOptimization(OptimizationMode.Full);
    }
    
    private async Task RunOptimization(OptimizationMode mode)
    {
        // 아이템 풀에서 아이템 가져오기
        if (ItemPool.Count == 0)
        {
            StatusMessage = "아이템 풀에 아이템을 추가해주세요!";
            return;
        }
        
        // 아이템 풀의 아이템들로 인벤토리 생성
        var totalSlots = 24 + ExtraSlots;
        int cols = 6;
        int rows = (totalSlots + 5) / 6;  // 올림 나눗셈
        var inventory = new InventoryState(cols, rows);
        
        // 아이템 풀의 아이템들을 인벤토리에 배치 (임의 위치)
        var items = ItemPool.Select(e => e.Item).ToList();
        for (int i = 0; i < Math.Min(items.Count, totalSlots); i++)
        {
            inventory.SetItem(i, items[i]);
        }
        
        IsOptimizing = true;
        StatusMessage = mode == OptimizationMode.Quick ? "빠른 최적화 실행 중..." : "완전 최적화 실행 중...";
        
        try
        {
            var progress = new Progress<string>(msg => StatusMessage = msg);
            // 우선 강화 아티팩트 ID 추출
            var priorityArtifactIds = ItemPool
                .Where(e => e.IsPriority && e.Item.Type == ItemType.Artifact)
                .Select(e => e.Item.DataId)
                .Distinct()
                .ToList();
            
            var result = await _optimizerService.OptimizeAsync(
                inventory, 
                _searchViewModel.Artifacts, 
                _searchViewModel.Slabs,
                priorityArtifactIds,
                mode, 
                progress
            );
            ApplyOptimizationResult(result);
            OptimizationResult = "최고점: " + result.BestScore.ToString("F2") + " / 시간: " + result.ElapsedTime.TotalSeconds.ToString("F1") + "초";
            StatusMessage = "최적화 완료!";
        }
        catch (Exception ex)
        {
            StatusMessage = "오류: " + ex.Message;
        }
        finally
        {
            IsOptimizing = false;
        }
    }
    
    private void ApplyOptimizationResult(OptimizationResult result)
    {
        CurrentInventory = result.BestState.Clone();
        UpdateInventorySlots(result.BestState);
        UpdateCurrentScore();
    }
}

/// <summary>
/// 인벤토리 슬롯 ViewModel
/// </summary>
public partial class InventorySlotViewModel : ObservableObject
{
    [ObservableProperty]
    private string _name = "";
    
    [ObservableProperty]
    private string _levelText = "";
    
    [ObservableProperty]
    private string _background = "#FFFFFF";
    
    /// <summary>
    /// 슬롯 활성화 여부 (초과 슬롯은 비활성화)
    /// </summary>
    [ObservableProperty]
    private bool _isEnabled = true;
}

/// <summary>
/// 아이템 풀 항목 (검색으로 추가된 아이템)
/// </summary>
public record ItemPoolEntry(
    int ItemId,              // 고유 ID (각 아이템마다 다름)
    InventoryItem Item,      // 아이템 데이터
    string DisplayName,      // 표시 이름
    bool IsPriority = false  // 우선 강화 여부
);
