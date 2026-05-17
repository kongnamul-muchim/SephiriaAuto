using System.Diagnostics;
using SephiriaOptimizer.Models;
using SephiriaOptimizer.Services;
using SephiriaOptimizer.Algorithms;

namespace SephiriaOptimizer.Tests.Simulation;

public class DrySlabSimulation
{
    [Fact]
    public static async Task Run_DrySlab_Simulation()
    {
        string basePath = @"C:\Users\user\OneDrive\Desktop\SephiriaAuto";
        var loader = new CsvDataLoader();
        var artifacts = await loader.LoadArtifactsAsync(Path.Combine(basePath, "아티펙트_데이터.csv"));
        var slabs = await loader.LoadSlabsAsync(Path.Combine(basePath, "석판_데이터.csv"));

        int contractId = 0;   // 간이 계약서 is first entry in CSV
        int hornId = 164;     // 알폰소의 뿔 is at line 166 (0-indexed: 164)
        int dryId = 0;        // 건조 is first slab entry in CSV

        var contract = artifacts[contractId];
        var horn = artifacts[hornId];
        var dry = slabs[dryId];

        Console.WriteLine($"\n간이 계약서(ID={contractId}, MaxLv={contract.MaxLevel})");
        Console.WriteLine($"알폰소의 뿔(ID={hornId}, MaxLv={horn.MaxLevel})");
        Console.WriteLine($"건조(ID={dryId})");
        Console.WriteLine($"건조 효과맵: {string.Join("; ", dry.EffectMap.Select(e => $"({e.OffsetCol},{e.OffsetRow}):{e.Modifier}"))}");
        Console.WriteLine($"건조 회전가능: {dry.Rotatable}");
        Console.WriteLine($"건조 활성화조건: {(dry.HasActivationCondition ? string.Join(", ", dry.ActivationConditions.Select(c => c.Type)) : "없음")}");

        // Test 1: BaseLevel=0
        Console.WriteLine("\n============================================");
        Console.WriteLine("테스트 1: BaseLevel=0 (검색 기본 추가)");
        Console.WriteLine("============================================");
        
        var inventory = new InventoryState(6, 4);
        inventory.SetItem(0, new InventoryItem(ItemType.Artifact, contractId, 0, 0));
        inventory.SetItem(1, new InventoryItem(ItemType.Artifact, hornId, 0, 0));
        inventory.SetItem(2, new InventoryItem(ItemType.Slab, dryId, 0, 0));
        inventory.SetItem(3, new InventoryItem(ItemType.Slab, dryId, 0, 0));

        var calculator = new InventoryScoreCalculator();
        var ga = new ParallelGeneticAlgorithmOptimizer(calculator);

        Console.WriteLine("최적화 실행 중...");
        var sw = Stopwatch.StartNew();
        var result = await ga.RunAsync(inventory, artifacts, slabs, new List<int>(),
            new Progress<string>(msg => Console.WriteLine($"  {msg}")), CancellationToken.None);
        sw.Stop();

        Console.WriteLine($"\n점수: {result.BestScore:F2} | 시간: {sw.Elapsed.TotalSeconds:F1}초 | {result.Generations}세대");
        PrintGrid(result.BestState, artifacts, slabs);
        
        var breakdown = calculator.CalculateWithBreakdown(result.BestState, artifacts, slabs);
        PrintBreakdown(breakdown, result.BestState, artifacts);

        // Test 2: BaseLevel up  
        Console.WriteLine("\n============================================");
        Console.WriteLine("테스트 2: BaseLevel up (간이계약서=4, 알폰소의뿔=7)");
        Console.WriteLine("============================================");
        
        var inventory2 = new InventoryState(6, 4);
        inventory2.SetItem(0, new InventoryItem(ItemType.Artifact, contractId, 4, 0));
        inventory2.SetItem(1, new InventoryItem(ItemType.Artifact, hornId, 7, 0));
        inventory2.SetItem(2, new InventoryItem(ItemType.Slab, dryId, 0, 0));
        inventory2.SetItem(3, new InventoryItem(ItemType.Slab, dryId, 0, 0));

        Console.WriteLine("최적화 실행 중...");
        sw.Restart();
        var result2 = await ga.RunAsync(inventory2, artifacts, slabs, new List<int>(),
            new Progress<string>(msg => Console.WriteLine($"  {msg}")), CancellationToken.None);
        sw.Stop();

        Console.WriteLine($"\n점수: {result2.BestScore:F2} | 시간: {sw.Elapsed.TotalSeconds:F1}초 | {result2.Generations}세대");
        PrintGrid(result2.BestState, artifacts, slabs);
        
        var breakdown2 = calculator.CalculateWithBreakdown(result2.BestState, artifacts, slabs);
        PrintBreakdown(breakdown2, result2.BestState, artifacts);

        // Test 3: Multiple runs to see if placement varies
        Console.WriteLine("\n============================================");
        Console.WriteLine("테스트 3: 5회 반복 실행 (배치 일관성 확인)");
        Console.WriteLine("============================================");
        
        for (int run = 0; run < 5; run++)
        {
            var inv3 = new InventoryState(6, 4);
            inv3.SetItem(0, new InventoryItem(ItemType.Artifact, contractId, 0, 0));
            inv3.SetItem(1, new InventoryItem(ItemType.Artifact, hornId, 0, 0));
            inv3.SetItem(2, new InventoryItem(ItemType.Slab, dryId, 0, 0));
            inv3.SetItem(3, new InventoryItem(ItemType.Slab, dryId, 0, 0));

            var result3 = await ga.RunAsync(inv3, artifacts, slabs, new List<int>(), null, CancellationToken.None);
            Console.WriteLine($"\n실행 {run+1}: 점수={result3.BestScore:F2}");
            PrintGrid(result3.BestState, artifacts, slabs);
        }

        Console.WriteLine("\n=== 시뮬레이션 완료 ===");
    }

    static void PrintGrid(InventoryState state, List<Artifact> artifacts, List<Slab> slabs)
    {
        int cols = state.Width;
        int rows = state.Height;
        
        for (int r = 0; r < rows; r++)
        {
            Console.Write($"  ");
            for (int c = 0; c < cols; c++)
            {
                int idx = r * cols + c;
                var item = state.Slots[idx];
                if (item == null || item.Type == ItemType.None)
                    Console.Write("  .  ");
                else if (item.Type == ItemType.Artifact)
                {
                    var art = artifacts[item.DataId];
                    Console.Write($"{art.Name,6}");
                }
                else if (item.Type == ItemType.Slab)
                {
                    var slab = slabs[item.DataId];
                    Console.Write($"[{slab.Name}]");
                }
                Console.Write(" ");
            }
            Console.WriteLine();
        }
    }

    static void PrintBreakdown(ScoreBreakdown breakdown, InventoryState state, List<Artifact> artifacts)
    {
        Console.WriteLine($"\n  기본={breakdown.ArtifactBaseScore:F2}, 보너스={breakdown.SlabBonusScore:F2}, 페널티={breakdown.ConstraintPenalty:F2}, 총점={breakdown.TotalScore:F2}");
        
        foreach (var kv in breakdown.SlotDetails.OrderBy(k => k.Key))
        {
            var d = kv.Value;
            var item = state.Slots[kv.Key];
            if (item?.IsArtifact == true)
            {
                var art = artifacts[item.DataId];
                int delta = d.ModifiedLevel - d.BaseLevel;
                Console.WriteLine($"  [{kv.Key,2}] {art.Name,-12}: Lv.{d.BaseLevel}->{d.ModifiedLevel} ({(delta > 0 ? "+" : "")}{delta}) 점수={d.BaseScore + d.SlabBonus:F1}");
            }
        }
    }
}
