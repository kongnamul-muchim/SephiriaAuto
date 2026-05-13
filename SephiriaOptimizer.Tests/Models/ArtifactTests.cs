using SephiriaOptimizer.Models;
using SephiriaOptimizer.Services;

namespace SephiriaOptimizer.Tests.Models;

/// <summary>
/// Artifact 데이터 클래스 테스트
/// </summary>
public class ArtifactTests
{
    [Fact]
    public void Create_Artifact_WithValidData()
    {
        // Arrange
        var id = 1;
        var name = "간이 계약서";
        var maxLevel = 4;
        var isUnique = true;
        var constraint = "";
        
        // Act
        var artifact = new Artifact(id, name, maxLevel, isUnique, constraint);
        
        // Assert
        Assert.Equal(id, artifact.Id);
        Assert.Equal(name, artifact.Name);
        Assert.Equal(maxLevel, artifact.MaxLevel);
        Assert.True(artifact.IsUnique);
        Assert.False(artifact.HasConstraint);
    }
    
    [Fact]
    public void Create_Artifact_WithConstraint()
    {
        // Arrange
        var constraintText = "인벤토리 가장 아래 칸에 있을 때 효과 발동";
        var artifact = new Artifact(
            Id: 26,
            Name: "은접시",
            MaxLevel: 2,
            IsUnique: true,
            Constraint: constraintText,
            ConstraintType: Artifact.ParseConstraint(constraintText)  // ★ 명시적 파싱 필요
        );
        
        // Assert
        Assert.True(artifact.IsUniqueArtifact);
        Assert.True(artifact.HasConstraint);
        Assert.Contains("가장 아래", artifact.Constraint);
    }
    
    [Fact]
    public void Create_NonUnique_Artifact()
    {
        // Arrange
        var artifact = new Artifact(
            Id: 8,
            Name: "말라버린 꽃",
            MaxLevel: 2,
            IsUnique: false,
            Constraint: null
        );
        
        // Assert
        Assert.False(artifact.IsUniqueArtifact);
        Assert.False(artifact.HasConstraint);
    }
}
