using System.Collections.Concurrent;

namespace SephiriaOptimizer.Utils;

/// <summary>
/// 객체 풀 - 가비지 컬렉션 최소화를 위한 객체 재사용
/// </summary>
public class ObjectPool<T> where T : class, new()
{
    private readonly ConcurrentBag<T> _objects = new();
    private readonly Func<T> _objectFactory;
    
    public ObjectPool(Func<T>? objectFactory = null)
    {
        _objectFactory = objectFactory ?? (() => new T());
    }
    
    /// <summary>
    /// 풀에서 객체 가져오기
    /// </summary>
    public T Get()
    {
        if (_objects.TryTake(out var obj))
            return obj;
        
        return _objectFactory();
    }
    
    /// <summary>
    /// 풀에 객체 반납
    /// </summary>
    public void Return(T obj)
    {
        _objects.Add(obj);
    }
}

/// <summary>
/// 재사용 가능한 객체 (초기화 지원)
/// </summary>
public interface IPoolable
{
    void Reset();
}

/// <summary>
/// 제네릭 객체 풀 (IPoolable 지원)
/// </summary>
public class PoolablePool<T> where T : class, IPoolable, new()
{
    private readonly ConcurrentBag<T> _objects = new();
    private readonly Func<T> _objectFactory;
    
    public PoolablePool(Func<T>? objectFactory = null)
    {
        _objectFactory = objectFactory ?? (() => new T());
    }
    
    public T Get()
    {
        if (_objects.TryTake(out var obj))
        {
            obj.Reset();
            return obj;
        }
        
        return _objectFactory();
    }
    
    public void Return(T obj)
    {
        obj.Reset();
        _objects.Add(obj);
    }
}
