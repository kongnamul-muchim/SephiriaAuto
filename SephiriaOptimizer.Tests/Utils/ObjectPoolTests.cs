using SephiriaOptimizer.Utils;

namespace SephiriaOptimizer.Tests.Utils;

/// <summary>
/// ObjectPool 테스트
/// </summary>
public class ObjectPoolTests
{
    [Fact]
    public void Get_CreatesNewObject_WhenPoolIsEmpty()
    {
        // Arrange
        var pool = new ObjectPool<TestClass>();
        
        // Act
        var obj = pool.Get();
        
        // Assert
        Assert.NotNull(obj);
    }
    
    [Fact]
    public void Return_AllowsReuse()
    {
        // Arrange
        var pool = new ObjectPool<TestClass>();
        var obj1 = pool.Get();
        
        // Act
        pool.Return(obj1);
        var obj2 = pool.Get();
        
        // Assert
        Assert.Same(obj1, obj2);  // 같은 객체 재사용
    }
    
    [Fact]
    public void PoolablePool_ResetsObject()
    {
        // Arrange
        var pool = new PoolablePool<TestPoolable>();
        var obj = pool.Get();
        obj.Value = 42;
        
        // Act
        pool.Return(obj);
        var obj2 = pool.Get();
        
        // Assert
        Assert.Equal(0, obj2.Value);  // 초기화됨
    }
    
    [Fact]
    public void Get_CreatesMultipleObjects()
    {
        // Arrange
        var pool = new ObjectPool<TestClass>();
        
        // Act
        var obj1 = pool.Get();
        var obj2 = pool.Get();
        
        // Assert
        Assert.NotSame(obj1, obj2);  // 서로 다른 객체
    }
}

public class TestClass
{
    public string Name { get; set; } = "Test";
}

public class TestPoolable : IPoolable
{
    public int Value { get; set; }
    
    public void Reset()
    {
        Value = 0;
    }
}
