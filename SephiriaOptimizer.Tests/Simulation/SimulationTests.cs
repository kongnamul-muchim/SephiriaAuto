using System.Diagnostics;
using SephiriaOptimizer.Models;
using SephiriaOptimizer.Services;
using SephiriaOptimizer.Algorithms;
using SephiriaOptimizer.Utils;

namespace SephiriaOptimizer.Tests.Simulation;

/// <summary>
/// 실제 CSV 데이터로 시뮬레이션을 돌려서 버그나 로직 오류를 찾는 테스트
/// </summary>
public class SimulationTests
{
    private readonly CsvDataLoader _dataLoader = new();
    private readonly InventoryScoreCalculator _calculator = new();
    private List<Artifact> _artifacts = null!;
    private List<Slab> _slabs = null!;

    private async Task LoadDataAsync()
    {
        if (_artifacts != null) return;
        var basePath = TestDataHelper.FindSolutionRoot();
        _artifacts = await _dataLoader.LoadArtifactsAsync(Path.Combine(basePath, "아티펙트_데이터.csv"));
        _slabs = await _dataLoader.LoadSlabsAsync(Path.Combine(basePath, "석판_데이터.csv"));
    }

    /// <summary>
    /// 시뮬레이션 1: 기본 GA 최적화 - 다양한 아이템 구성으로 테스트
    /// </summary>
    [Fact]
    public async Task Simulate_GA_BasicOptimization()
    {
        await LoadDataAsync();
        var ga = new GeneticAlgorithmOptimizer(_calculator);
        var inventory = CreateDiverseInventory();

        var sw = Stopwatch.StartNew();
        var result = await ga.RunAsync(inventory, _artifacts, _slabs, new List<int>(),
            new Progress<string>(msg => Debug.WriteLine($"[GA] {msg}")), CancellationToken.None);
        sw.Stop();

        Debug.WriteLine($"=== GA 기본 최적화 ===");
        Debug.WriteLine($"점수: {result.BestScore:F2}");
        Debug.WriteLine($"시간: {sw.Elapsed.TotalSeconds:F1}초");
        Debug.WriteLine($"세대: {result.Generations}");
        Debug.WriteLine($"평가: {result.EvaluatedCount}");

        Assert.NotNull(result.BestState);
        Assert.True(result.BestScore > 0, "점수가 0보다 커야 함");
        Assert.True(sw.Elapsed.TotalSeconds < 120, "2분 이내 완료");
        Assert.False(result.BestState.HasDuplicateUniqueArtifacts(_artifacts), "고유 아티팩트 중복 없어야 함");
    }

    /// <summary>
    /// 시뮬레이션 2: 병렬 GA 최적화
    /// </summary>
    [Fact]
    public async Task Simulate_ParallelGA_BasicOptimization()
    {
        await LoadDataAsync();
        var pga = new ParallelGeneticAlgorithmOptimizer(_calculator);
        var inventory = CreateDiverseInventory();

        var sw = Stopwatch.StartNew();
        var result = await pga.RunAsync(inventory, _artifacts, _slabs, new List<int>(),
            new Progress<string>(msg => Debug.WriteLine($"[PGA] {msg}")), CancellationToken.None);
        sw.Stop();

        Debug.WriteLine($"=== 병렬 GA 기본 최적화 ===");
        Debug.WriteLine($"점수: {result.BestScore:F2}");
        Debug.WriteLine($"시간: {sw.Elapsed.TotalSeconds:F1}초");
        Debug.WriteLine($"세대: {result.Generations}");

        Assert.NotNull(result.BestState);
        Assert.True(result.BestScore > 0, "점수가 0보다 커야 함");
        Assert.True(result.BestState.SlabSlotIndices.Count > 0, "석판이 배치되어야 함");
    }

    /// <summary>
    /// 시뮬레이션 3: 백트래킹 최적화 (작은 인벤토리)
    /// </summary>
    [Fact]
    public async Task Simulate_Backtracking_SmallInventory()
    {
        await LoadDataAsync();
        var bt = new BacktrackingOptimizer(_calculator);
        var inventory = new InventoryState(6, 4);

        // 작은 인벤토리: 아티팩트 3개 + 석판 1개
        inventory.SetItem(0, new InventoryItem(ItemType.Artifact, 5, 3, 0));
        inventory.SetItem(1, new InventoryItem(ItemType.Artifact, 10, 2, 0));
        inventory.SetItem(2, new InventoryItem(ItemType.Artifact, 15, 4, 0));
        inventory.SetItem(3, new InventoryItem(ItemType.Slab, 0, 0, 0));  // Dry slab

        var result = await bt.RunAsync(inventory, _artifacts, _slabs,
            new Progress<string>(msg => Debug.WriteLine($"[BT] {msg}")), CancellationToken.None);

        Assert.NotNull(result.BestState);
        Assert.True(result.BestScore > 0);
        Assert.True(result.EvaluatedCount > 0, "최소 1회 이상 평가되어야 함");
    }

    /// <summary>
    /// 시뮬레이션 4: 우선 강화 아티팩트가 있는 경우
    /// </summary>
    [Fact]
    public async Task Simulate_WithPriorityArtifacts()
    {
        await LoadDataAsync();
        var ga = new GeneticAlgorithmOptimizer(_calculator);
        var inventory = CreateDiverseInventory();

        // 0번, 1번 아티팩트를 우선 강화로 지정
        var priorityIds = new List<int> { 0, 1 };

        var sw = Stopwatch.StartNew();
        var result = await ga.RunAsync(inventory, _artifacts, _slabs, priorityIds,
            new Progress<string>(msg => Debug.WriteLine($"[PRIO] {msg}")), CancellationToken.None);
        sw.Stop();

        Debug.WriteLine($"=== 우선 강화 최적화 ===");
        Debug.WriteLine($"점수: {result.BestScore:F2}");
        Debug.WriteLine($"시간: {sw.Elapsed.TotalSeconds:F1}초");

        Assert.NotNull(result.BestState);
        Assert.True(result.BestScore > 0);
        Assert.True(sw.Elapsed.TotalSeconds < 120);
    }

    /// <summary>
    /// 시뮬레이션 5: IGNORE 효과가 있는 석판 테스트
    /// </summary>
    [Fact]
    public async Task Simulate_IgnoreEffectSlab()
    {
        await LoadDataAsync();

        // IGNORE 효과석이 있는지 CSV에서 찾기
        var ignoreSlabs = _slabs.Where(s =>
            s.EffectMap.Any(e => e.IsIgnore)).ToList();

        Debug.WriteLine($"IGNORE 효과석: {ignoreSlabs.Count}개 발견");
        foreach (var slab in ignoreSlabs)
        {
            Debug.WriteLine($"  - {slab.Name} ({slab.Id})");
        }

        // IGNORE 석판이 있으면 실제 시뮬레이션
        if (ignoreSlabs.Count > 0)
        {
            var ga = new GeneticAlgorithmOptimizer(_calculator);
            var inventory = CreateDiverseInventory();

            // IGNORE 석판 추가
            inventory.SetItem(5, new InventoryItem(ItemType.Slab, _slabs.IndexOf(ignoreSlabs[0]), 0, 0));

            var result = await ga.RunAsync(inventory, _artifacts, _slabs, new List<int>(), null, CancellationToken.None);
            Assert.NotNull(result.BestState);
            Assert.True(result.BestScore >= 0);
        }
    }

    /// <summary>
    /// 시뮬레이션 6: 석판 활성화 조건 테스트 (BottomRow, TopRow 등)
    /// </summary>
    [Fact]
    public async Task Simulate_ActivationConditions()
    {
        await LoadDataAsync();

        var slabsWithConditions = _slabs.Where(s => s.HasActivationCondition).ToList();
        Debug.WriteLine($"활성화 조건 있는 석판: {slabsWithConditions.Count}개");

        foreach (var slab in slabsWithConditions.Take(5))
        {
            var conditions = string.Join(", ", slab.ActivationConditions.Select(c => c.Type));
            Debug.WriteLine($"  - {slab.Name}: [{conditions}]");
        }

        // 활성화 조건이 있는 석판을 배치하고 점수가 정상 계산되는지 확인
        if (slabsWithConditions.Count > 0)
        {
            var inventory = new InventoryState(6, 4);
            var slabData = slabsWithConditions[0];
            string conditionType = slabData.ActivationConditions.First().Type.ToString();

            // 조건에 맞는 위치에 석판 배치
            int slabSlot = FindSlotForCondition(slabData, inventory);
            inventory.SetItem(slabSlot, new InventoryItem(ItemType.Slab, _slabs.IndexOf(slabData), 0, 0));
            inventory.SetItem(0, new InventoryItem(ItemType.Artifact, 0, 3, 0));

            var breakdown = _calculator.CalculateWithBreakdown(inventory, _artifacts, _slabs);
            Debug.WriteLine($"활성화 조건({conditionType}) 슬롯{slabSlot}: 점수={breakdown.TotalScore}");

            // 활성화된 석판은 보너스를 줘야 함 (슬롯 범위 내에 아티팩트가 있으면)
            Assert.True(breakdown.TotalScore > 0);
        }
    }

    /// <summary>
    /// 시뮬레이션 7: 제약 조건이 있는 아티팩트 테스트
    /// </summary>
    [Fact]
    public async Task Simulate_ConstrainedArtifacts()
    {
        await LoadDataAsync();

        var constrainedArtifacts = _artifacts.Where(a => a.HasConstraint).ToList();
        Debug.WriteLine($"제약 조건 있는 아티팩트: {constrainedArtifacts.Count}개");

        foreach (var art in constrainedArtifacts.Take(5))
        {
            Debug.WriteLine($"  - {art.Name}: 제약={art.Constraint}, 타입={art.ConstraintType}");
        }

        // 제약 조건이 있는 아티팩트를 올바른 위치 / 잘못된 위치에 배치해서 점수 차이 확인
        if (constrainedArtifacts.Count > 0)
        {
            var art = constrainedArtifacts[0];
            int artId = _artifacts.IndexOf(art);

            // 올바른 위치에 배치
            var correctInventory = new InventoryState(6, 4);
            int correctSlot = FindSlotForConstraint(art, correctInventory);
            correctInventory.SetItem(correctSlot, new InventoryItem(ItemType.Artifact, artId, 3, 0));

            var correctScore = _calculator.Calculate(correctInventory, _artifacts, _slabs);

            // 잘못된 위치에 배치
            var wrongInventory = new InventoryState(6, 4);
            int wrongSlot = 0;
            // 제약 조건을 위반하는 슬롯 찾기
            if (art.ConstraintType == ArtifactConstraintType.BottomRow)
                wrongSlot = 0; // 최상단
            else if (art.ConstraintType == ArtifactConstraintType.TopRow)
                wrongSlot = 18; // 최하단
            else
                wrongSlot = 0;

            wrongInventory.SetItem(wrongSlot, new InventoryItem(ItemType.Artifact, artId, 3, 0));
            var wrongScore = _calculator.Calculate(wrongInventory, _artifacts, _slabs);

            Debug.WriteLine($"제약 테스트 - {art.Name}:");
            Debug.WriteLine($"  올바른 위치({correctSlot}) 점수: {correctScore}");
            Debug.WriteLine($"  잘못된 위치({wrongSlot}) 점수: {wrongScore}");

            // 제약 위반은 페널티가 있어야 하므로 정확한 위치 점수가 더 높거나 같아야 함
            Assert.True(correctScore >= wrongScore,
                $"제약 조건 위반 시 페널티가 적용되어야 함 (correct={correctScore}, wrong={wrongScore})");
        }
    }

    /// <summary>
    /// 시뮬레이션 8: 하얀 종이 콤보 조건 테스트
    /// </summary>
    [Fact]
    public async Task Simulate_WhitePaperCombo()
    {
        await LoadDataAsync();

        var whitePapers = _artifacts.Where(a => a.IsWhitePaper).ToList();
        Debug.WriteLine($"하얀 종이 아티팩트: {whitePapers.Count}개");

        if (whitePapers.Count > 0)
        {
            var ga = new ParallelGeneticAlgorithmOptimizer(_calculator);
            var inventory = new InventoryState(6, 4);

            // 하얀 종이를 인벤토리에 추가 (UserCombo 설정)
            int wpId = _artifacts.IndexOf(whitePapers[0]);
            inventory.SetItem(0, new InventoryItem(ItemType.Artifact, wpId, 1, 0, UserCombo: "동료"));

            // 주변에 콤보가 맞는 아티팩트 배치
            var comboArtifacts = _artifacts.Where(a =>
                a.Combo != null && a.Combo.Contains("동료") && !a.IsWhitePaper).ToList();

            if (comboArtifacts.Count > 0)
            {
                int comboId = _artifacts.IndexOf(comboArtifacts[0]);
                inventory.SetItem(1, new InventoryItem(ItemType.Artifact, comboId, 3, 0)); // 오른쪽
                inventory.SetItem(2, new InventoryItem(ItemType.Slab, 0, 0, 0));

                var result = await ga.RunAsync(inventory, _artifacts, _slabs, new List<int>(),
                    null, CancellationToken.None);
                Assert.NotNull(result.BestState);
                Assert.True(result.BestScore > 0);
            }
        }
    }

    /// <summary>
    /// 시뮬레이션 9: 큰 인벤토리 (42슬롯) 테스트
    /// </summary>
    [Fact]
    public async Task Simulate_LargeInventory()
    {
        await LoadDataAsync();

        // 42슬롯 인벤토리 시뮬레이션
        var (width, height, extraSlots) = SlotMath.CalculateInventorySize(18);
        var inventory = new InventoryState(width, height);

        // 많은 아이템 배치
        for (int i = 0; i < Math.Min(15, _artifacts.Count); i++)
        {
            if (i < 24) // 기본 슬롯에만 배치
                inventory.SetItem(i, new InventoryItem(ItemType.Artifact, i, 2 + (i % 3), 0));
        }

        // 여러 석판 배치
        for (int i = 0; i < Math.Min(5, _slabs.Count); i++)
        {
            int slot = 20 + i;
            if (slot < inventory.SlotCount)
                inventory.SetItem(slot, new InventoryItem(ItemType.Slab, i, 0, 0));
        }

        var ga = new ParallelGeneticAlgorithmOptimizer(_calculator);
        var sw = Stopwatch.StartNew();
        var result = await ga.RunAsync(inventory, _artifacts, _slabs, new List<int>(),
            new Progress<string>(msg => Debug.WriteLine($"[LARGE] {msg}")), CancellationToken.None);
        sw.Stop();

        Debug.WriteLine($"=== 대형 인벤토리 (42슬롯) ===");
        Debug.WriteLine($"점수: {result.BestScore:F2}");
        Debug.WriteLine($"시간: {sw.Elapsed.TotalSeconds:F1}초");
        Debug.WriteLine($"세대: {result.Generations}");

        Assert.NotNull(result.BestState);
        Assert.True(result.BestScore > 0);
        Assert.False(result.BestState.HasDuplicateUniqueArtifacts(_artifacts));
    }

    /// <summary>
    /// 시뮬레이션 10: Quick 모드 vs Full 모드 비교
    /// </summary>
    [Fact]
    public async Task Simulate_QuickVsFullMode()
    {
        await LoadDataAsync();

        var service = new OptimizerService(_calculator);
        var inventory = CreateDiverseInventory();

        // Quick 모드
        var swQuick = Stopwatch.StartNew();
        var quickResult = await service.OptimizeAsync(inventory, _artifacts, _slabs,
            new List<int>(), OptimizationMode.Quick, null, CancellationToken.None);
        swQuick.Stop();

        // Full 모드
        var swFull = Stopwatch.StartNew();
        var fullResult = await service.OptimizeAsync(inventory, _artifacts, _slabs,
            new List<int>(), OptimizationMode.Full, null, CancellationToken.None);
        swFull.Stop();

        Debug.WriteLine($"=== Quick vs Full ===");
        Debug.WriteLine($"Quick: {quickResult.BestScore:F2}점 / {swQuick.Elapsed.TotalSeconds:F1}초 / {quickResult.Generations}세대");
        Debug.WriteLine($"Full:  {fullResult.BestScore:F2}점 / {swFull.Elapsed.TotalSeconds:F1}초 / {fullResult.Generations}세대");

        Assert.NotNull(quickResult.BestState);
        Assert.NotNull(fullResult.BestState);
        Assert.True(quickResult.BestScore > 0);
        Assert.True(fullResult.BestScore >= 0);
    }

    /// <summary>
    /// 시뮬레이션 11: 랜덤 인벤토리 크기 + 랜덤 채움 비율로 다회 시뮬레이션
    /// </summary>
    [Fact]
    public async Task Simulate_RandomizedInventorySizes()
    {
        await LoadDataAsync();
        var random = new Random(42); // 고정 시드로 재현 가능
        var ga = new GeneticAlgorithmOptimizer(_calculator);

        for (int iter = 0; iter < 3; iter++)
        {
            int extraSlots = random.Next(0, 19); // 0~18 → 24~42칸
            var (width, height, _) = SlotMath.CalculateInventorySize(extraSlots);
            var inventory = new InventoryState(width, height);
            int totalSlots = 24 + extraSlots;

            // 랜덤: 많이 채울지(70%) vs 적게 채울지(30%)
            bool fillHeavy = random.NextDouble() < 0.7;
            int artifactCount = fillHeavy
                ? random.Next(Math.Max(1, totalSlots - 8), Math.Min(totalSlots - 2, _artifacts.Count))
                : random.Next(1, Math.Min(8, _artifacts.Count));
            int slabCount = random.Next(1, Math.Min(6, _slabs.Count));

            // 석판 먼저 배치
            int placed = 0;
            for (int i = 0; i < slabCount && i < _slabs.Count; i++)
            {
                var empty = inventory.GetEmptySlotIndices().ToList();
                if (empty.Count == 0) break;
                inventory.SetItem(empty[random.Next(empty.Count)],
                    new InventoryItem(ItemType.Slab, i, 0, random.Next(0, 4)));
                placed++;
            }

            // 아티팩트 배치
            for (int i = 0; i < artifactCount && i + placed < totalSlots && i < _artifacts.Count; i++)
            {
                var empty = inventory.GetEmptySlotIndices().ToList();
                if (empty.Count == 0) break;
                int lv = _artifacts[i].MaxLevel > 0 ? random.Next(0, _artifacts[i].MaxLevel + 1) : 0;
                inventory.SetItem(empty[random.Next(empty.Count)],
                    new InventoryItem(ItemType.Artifact, i, lv, 0));
            }

            var sw = Stopwatch.StartNew();
            var progress = new Progress<string>(msg => {
                Console.WriteLine($"[RND#{iter + 1}] {msg}");
                Debug.WriteLine($"[RND#{iter + 1}] {msg}");
            });
            var result = await ga.RunAsync(inventory, _artifacts, _slabs, new List<int>(),
                progress, CancellationToken.None);
            sw.Stop();

            Debug.WriteLine($"=== 랜덤 시뮬레이션 #{iter + 1} ===");
            Debug.WriteLine($"  슬롯: {totalSlots}칸 | 아티팩트: {artifactCount}개 | 석판: {slabCount}개 | 많이채움: {fillHeavy}");
            Debug.WriteLine($"  점수: {result.BestScore:F2} | 시간: {sw.Elapsed.TotalSeconds:F1}초 | 세대: {result.Generations}");
            Debug.WriteLine($"  고유중복: {result.BestState.HasDuplicateUniqueArtifacts(_artifacts)}");

            Assert.NotNull(result.BestState);
            Assert.False(result.BestState.HasDuplicateUniqueArtifacts(_artifacts),
                $"반복 {iter + 1}: 고유 아티팩트 중복 발생!");
        }
    }

    // ============ 헬퍼 메서드 ============

    private InventoryState CreateDiverseInventory()
    {
        var inventory = new InventoryState(6, 4);

        // 다양한 아티팩트 배치
        if (_artifacts.Count >= 8)
        {
            inventory.SetItem(0, new InventoryItem(ItemType.Artifact, 0, _artifacts[0].MaxLevel > 0 ? _artifacts[0].MaxLevel / 2 : 1, 0));
            inventory.SetItem(1, new InventoryItem(ItemType.Artifact, 2, _artifacts[2].MaxLevel > 0 ? _artifacts[2].MaxLevel / 2 : 1, 0));
            inventory.SetItem(2, new InventoryItem(ItemType.Artifact, 4, _artifacts[4].MaxLevel > 0 ? _artifacts[4].MaxLevel / 2 : 1, 0));
            inventory.SetItem(3, new InventoryItem(ItemType.Artifact, 6, _artifacts[6].MaxLevel > 0 ? _artifacts[6].MaxLevel / 2 : 1, 0));
            inventory.SetItem(4, new InventoryItem(ItemType.Artifact, 8, _artifacts[8].MaxLevel > 0 ? _artifacts[8].MaxLevel / 2 : 1, 0));

            // 석판 배치 (Dry, Approximation 등)
            if (_slabs.Count >= 3)
            {
                inventory.SetItem(5, new InventoryItem(ItemType.Slab, 0, 0, 0));      // Dry
                inventory.SetItem(10, new InventoryItem(ItemType.Slab, 1, 0, 0));     // Approximation
                inventory.SetItem(15, new InventoryItem(ItemType.Slab, 2, 0, 0));     // Chivalry
            }
        }

        return inventory;
    }

    private static int FindSlotForCondition(Slab slab, InventoryState inventory)
    {
        var conditions = slab.ActivationConditions;
        if (conditions.Count == 0) return 0;

        return conditions[0].Type switch
        {
            ActivationConditionType.BottomRow => inventory.GetIndexAt(0, inventory.Height - 1),
            ActivationConditionType.TopRow => inventory.GetIndexAt(0, 0),
            ActivationConditionType.LeftColumn => inventory.GetIndexAt(0, 1),
            ActivationConditionType.RightColumn => inventory.GetIndexAt(inventory.Width - 1, 1),
            _ => 0
        };
    }

    private static int FindSlotForConstraint(Artifact artifact, InventoryState inventory)
    {
        return artifact.ConstraintType switch
        {
            ArtifactConstraintType.BottomRow => inventory.GetIndexAt(0, inventory.Height - 1),
            ArtifactConstraintType.TopRow => inventory.GetIndexAt(0, 0),
            ArtifactConstraintType.OnEdge => inventory.GetIndexAt(0, 1),
            ArtifactConstraintType.NotOnEdge => inventory.GetIndexAt(1, 1),
            ArtifactConstraintType.BothAdjacentEmpty => 1, // 슬롯 1은 양옆(0,2)이 비어있을 때
            _ => 0
        };
    }
}
