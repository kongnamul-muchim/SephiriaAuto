using System.Collections.Concurrent;
using SephiriaOptimizer.Models;

namespace SephiriaOptimizer.Utils;

/// <summary>
/// InventoryState 객체 풀 - GA 세대 전환 시 GC 부하 최소화
/// 크기가 다른 인벤토리는 별도 풀에서 관리
/// </summary>
public class InventoryStatePool
{
    private readonly ConcurrentDictionary<long, ConcurrentBag<InventoryState>> _pools = new();
    private readonly int _defaultWidth;
    private readonly int _defaultHeight;

    public InventoryStatePool(int defaultWidth = 6, int defaultHeight = 4)
    {
        _defaultWidth = defaultWidth;
        _defaultHeight = defaultHeight;
    }

    private static long GetKey(int width, int height) => (long)width << 32 | (uint)height;

    /// <summary>
    /// 풀에서 InventoryState를 가져오거나 새로 생성
    /// </summary>
    public InventoryState Get(int? width = null, int? height = null)
    {
        var w = width ?? _defaultWidth;
        var h = height ?? _defaultHeight;
        var key = GetKey(w, h);

        if (_pools.TryGetValue(key, out var bag) && bag.TryTake(out var state))
        {
            state.Clear();
            return state;
        }

        return new InventoryState(w, h);
    }

    /// <summary>
    /// 사용이 끝난 InventoryState를 풀에 반납
    /// </summary>
    public void Return(InventoryState state)
    {
        var key = GetKey(state.Width, state.Height);
        var bag = _pools.GetOrAdd(key, _ => new ConcurrentBag<InventoryState>());
        bag.Add(state);
    }

    /// <summary>
    /// 풀 크기 통계 (디버깅용)
    /// </summary>
    public (int poolCount, int totalObjects) GetStats()
    {
        int total = 0;
        foreach (var bag in _pools.Values)
        {
            total += bag.Count;
        }
        return (_pools.Count, total);
    }
}
