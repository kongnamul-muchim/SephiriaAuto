using SephiriaOptimizer.Models;
using System.Globalization;
using System.IO;

namespace SephiriaOptimizer.Services;

/// <summary>
/// CSV 데이터 로드 서비스
/// </summary>
public interface IDataLoader
{
    /// <summary>
    /// 아티팩트 데이터를 로드합니다
    /// </summary>
    Task<List<Artifact>> LoadArtifactsAsync(string filePath);
    
    /// <summary>
    /// 석판 데이터를 로드합니다
    /// </summary>
    Task<List<Slab>> LoadSlabsAsync(string filePath);
}

/// <summary>
/// CSV 파일에서 데이터를 로드하는 서비스 구현
/// </summary>
public class CsvDataLoader : IDataLoader
{
    private static readonly string[] Utf8Bom = { "\xEF\xBB\xBF" };
    
    public async Task<List<Artifact>> LoadArtifactsAsync(string filePath)
    {
        var artifacts = new List<Artifact>();
        
        var lines = await File.ReadAllLinesAsync(filePath);
        
        // 헤더 스킵 (첫 번째 줄)
        for (int i = 1; i < lines.Length; i++)
        {
            var line = lines[i].Trim();
            if (string.IsNullOrEmpty(line))
                continue;
            
            var parts = ParseCsvLine(line);
            if (parts.Count < 4)
                continue;
            
            // 이름,최대레벨,고유,제약
            var name = parts[0].Trim();
            if (string.IsNullOrEmpty(name))
                continue;
            
            if (!int.TryParse(parts[1].Trim(), out int maxLevel))
                maxLevel = 0;
            
            var isUnique = parts[2].Trim().ToUpper() == "TRUE";
            var constraint = parts.Count > 3 ? parts[3].Trim() : null;
            if (string.IsNullOrEmpty(constraint))
                constraint = null;
            
            // 제약 조건 파싱
            var constraintType = Artifact.ParseConstraint(constraint);
            
            // 콤보 필드 파싱 (5번째 컬럼, 쉼표로 구분된 복수 콤보)
            var combo = ParseCombo(parts.Count > 4 ? parts[4].Trim() : null);
            
            artifacts.Add(new Artifact(
                Id: artifacts.Count,
                Name: name,
                MaxLevel: maxLevel,
                IsUnique: isUnique,
                Constraint: constraint,
                ConstraintType: constraintType,
                Combo: combo
            ));
        }
        
        return artifacts;
    }
    
    public async Task<List<Slab>> LoadSlabsAsync(string filePath)
    {
        var slabs = new List<Slab>();
        
        var lines = await File.ReadAllLinesAsync(filePath);
        
        // 헤더 스킵 (첫 번째 줄)
        for (int i = 1; i < lines.Length; i++)
        {
            var line = lines[i].Trim();
            if (string.IsNullOrEmpty(line))
                continue;
            
            var parts = ParseCsvLine(line);
            if (parts.Count < 5)
                continue;
            
            // 석판ID,석판이름,효과맵,회전가능,활성화조건
            var id = parts[0].Trim();
            var name = parts[1].Trim();
            var effectMapStr = parts[2].Trim();
            var rotatable = parts[3].Trim().ToUpper() == "O";
            var activationConditionStr = parts.Count > 4 ? parts[4].Trim() : "";
            
            var effectMap = ParseEffectMap(effectMapStr);
            var activationConditions = ParseActivationConditions(activationConditionStr);
            
            slabs.Add(new Slab(
                Id: id,
                Name: name,
                EffectMap: effectMap,
                Rotatable: rotatable,
                ActivationConditions: activationConditions
            ));
        }
        
        return slabs;
    }
    
    /// <summary>
    /// CSV 줄을 파싱 (콤마 구분, 따옴표 처리 지원, 괄호 내 콤마 무시)
    /// </summary>
    private static List<string> ParseCsvLine(string line)
    {
        var parts = new List<string>();
        var current = "";
        var inQuotes = false;
        var inParens = false;  // 괄호 안인지 추적
        
        for (int i = 0; i < line.Length; i++)
        {
            var c = line[i];
            
            if (c == '"')
            {
                inQuotes = !inQuotes;
                current += c;
            }
            else if (c == '(')
            {
                inParens = true;
                current += c;
            }
            else if (c == ')')
            {
                inParens = false;
                current += c;
            }
            else if (c == ',' && !inQuotes && !inParens)
            {
                parts.Add(current);
                current = "";
            }
            else
            {
                current += c;
            }
        }
        
        parts.Add(current);
        return parts;
    }
    
    /// <summary>
    /// 석판 효과 맵 문자열을 파싱
    /// 예: "(-1,0):+1;(0,1):+1"
    /// </summary>
    private static List<SlabEffect> ParseEffectMap(string effectMapStr)
    {
        var effects = new List<SlabEffect>();
        
        if (string.IsNullOrEmpty(effectMapStr))
            return effects;
        
        // 세미콜론으로 구분
        var effectParts = effectMapStr.Split(';', StringSplitOptions.RemoveEmptyEntries);
        
        foreach (var part in effectParts)
        {
            var effect = ParseSingleEffect(part.Trim());
            if (effect != null)
                effects.Add(effect);
        }
        
        return effects;
    }
    
    /// <summary>
    /// 단일 효과 파싱
    /// </summary>
    private static SlabEffect? ParseSingleEffect(string effectStr)
    {
        // 형식: (offsetCol,offsetRow):modifier 또는 (range):modifier
        var colonIndex = effectStr.IndexOf(':');
        if (colonIndex < 0)
            return null;
        
        var rangePart = effectStr.Substring(0, colonIndex).Trim();
        var modifierPart = effectStr.Substring(colonIndex + 1).Trim();
        
        // IGNORE 확인
        if (modifierPart.ToUpper() == "IGNORE")
        {
            var coords = ParseCoords(rangePart);
            if (coords != null)
            {
                return new SlabEffect(
                    OffsetCol: coords.Value.col,
                    OffsetRow: coords.Value.row,
                    Modifier: 0,
                    IsIgnore: true
                );
            }
            return null;
        }
        
        // 수정자 파싱
        if (!int.TryParse(modifierPart, out int modifier))
            return null;
        
        // 좌표 파싱
        var coords2 = ParseCoords(rangePart);
        if (coords2 == null)
            return null;
        
        return new SlabEffect(
            OffsetCol: coords2.Value.col,
            OffsetRow: coords2.Value.row,
            Modifier: modifier,
            IsIgnore: false
        );
    }
    
    /// <summary>
    /// 좌표 파arsing - 단순 좌표 또는 특수 범위
    /// </summary>
    private static (int col, int row)? ParseCoords(string rangePart)
    {
        // (ALL,0) 또는 (0,ROW_ALL) 등 특수 범위 처리
        if (rangePart.Contains("ALL") || rangePart.Contains("ROW") || rangePart.Contains("TOP") || rangePart.Contains("BOTTOM"))
        {
            return ParseSpecialCoords(rangePart);
        }
        
        // 일반 좌표: (-1,0) 형식
        if (rangePart.StartsWith("(") && rangePart.EndsWith(")"))
        {
            var inner = rangePart.Substring(1, rangePart.Length - 2);
            var parts = inner.Split(',');
            if (parts.Length == 2 &&
                int.TryParse(parts[0].Trim(), out int col) &&
                int.TryParse(parts[1].Trim(), out int row))
            {
                return (col, row);
            }
        }
        
        return null;
    }
    
    /// <summary>
    /// 특수 좌표 파싱 (ALL, ROW_ALL 등)
    /// </summary>
    private static (int col, int row)? ParseSpecialCoords(string rangePart)
    {
        // 특수 범위는 SlabEffectCoords 사용
        if (rangePart.Contains("ALL"))
        {
            // (ALL,0) = 열 전체, (0,ALL) = 행 전체
            if (rangePart == "(ALL,0)") return SlabEffectCoords.ColumnAll;
            if (rangePart == "(0,ALL)") return SlabEffectCoords.RowAll;
            if (rangePart == "(ALL,ALL)") return SlabEffectCoords.All;
        }
        
        if (rangePart.Contains("ROW_ALL"))
        {
            if (rangePart == "(0,ROW_ALL)") return SlabEffectCoords.RowAll;
        }
        
        if (rangePart.Contains("TOP_ROW"))
        {
            return SlabEffectCoords.TopRow;
        }
        
        if (rangePart.Contains("BOTTOM_ROW"))
        {
            return SlabEffectCoords.BottomRow;
        }
        
        if (rangePart.Contains("DIAG"))
        {
            return SlabEffectCoords.DiagonalSlash;
        }
        
        return null;
    }
    
    /// <summary>
    /// 콤보 필드 파싱 (쉼표로 구분된 복수 콤보)
    /// 예: "동료,마법공학" -> ["동료", "마법공학"]
    /// </summary>
    private static List<string>? ParseCombo(string? comboStr)
    {
        if (string.IsNullOrEmpty(comboStr))
            return null;
        
        // NONE이면 null 반환
        if (comboStr.ToUpper() == "NONE")
            return null;
        
        // 쉼표로 구분
        var combos = comboStr.Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(c => c.Trim())
            .Where(c => !string.IsNullOrEmpty(c))
            .ToList();
        
        return combos.Count > 0 ? combos : null;
    }
    
    /// <summary>
    /// 활성화 조건 파싱
    /// 예: "[위치] 최하단;[위치] 왼쪽 끝"
    /// </summary>
    private static List<ActivationCondition> ParseActivationConditions(string conditionStr)
    {
        var conditions = new List<ActivationCondition>();
        
        if (string.IsNullOrEmpty(conditionStr))
            return conditions;
        
        // 세미콜론으로 구분
        var parts = conditionStr.Split(';', StringSplitOptions.RemoveEmptyEntries);
        
        foreach (var part in parts)
        {
            var condition = ParseSingleCondition(part.Trim());
            if (condition != null)
                conditions.Add(condition);
        }
        
        return conditions;
    }
    
    /// <summary>
    /// 단일 활성화 조건 파싱
    /// </summary>
    private static ActivationCondition? ParseSingleCondition(string conditionStr)
    {
        if (string.IsNullOrEmpty(conditionStr))
            return null;
        
        // [위치] 키워드 확인
        if (!conditionStr.Contains("[위치]"))
            return null;
        
        var condition = new ActivationCondition(ActivationConditionType.None, conditionStr);
        
        if (conditionStr.Contains("최하단"))
            condition = condition with { Type = ActivationConditionType.BottomRow };
        else if (conditionStr.Contains("최상단"))
            condition = condition with { Type = ActivationConditionType.TopRow };
        else if (conditionStr.Contains("왼쪽 끝"))
            condition = condition with { Type = ActivationConditionType.LeftColumn };
        else if (conditionStr.Contains("오른쪽 끝"))
            condition = condition with { Type = ActivationConditionType.RightColumn };
        
        return condition;
    }
}
