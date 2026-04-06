using SephiriaOptimizer.Models;

namespace SephiriaOptimizer.Utils;

/// <summary>
/// 검색 자동완성을 위한 Trie 자료구조
/// </summary>
public class TrieNode
{
    public Dictionary<char, TrieNode> Children { get; } = new();
    public object? Data { get; set; }  // 완성 시 데이터 저장
    public bool IsEndOfWord { get; set; }
    
    /// <summary>
    /// 단어를 Trie 에 삽입
    /// </summary>
    public void Insert(string text, object data)
    {
        var node = this;
        foreach (var c in text.ToLower())
        {
            if (!node.Children.ContainsKey(c))
                node.Children[c] = new TrieNode();
            node = node.Children[c];
        }
        node.IsEndOfWord = true;
        node.Data = data;
    }
    
    /// <summary>
    /// 접두사로 시작하는 모든 단어 검색
    /// </summary>
    public List<SearchResult> FindPrefix(string prefix)
    {
        var node = this;
        
        // 접두사까지 이동
        foreach (var c in prefix.ToLower())
        {
            if (!node.Children.ContainsKey(c))
                return new List<SearchResult>();  // 없는 접두사
            node = node.Children[c];
        }
        
        // 해당 노드에서 하위 모든 단어 수집
        var results = new List<SearchResult>();
        CollectAllWords(node, prefix.ToLower(), results);
        return results;
    }
    
    /// <summary>
    /// 하위 모든 단어 수집 (재귀)
    /// </summary>
    private void CollectAllWords(TrieNode node, string currentWord, List<SearchResult> results)
    {
        if (node.IsEndOfWord && node.Data != null)
        {
            results.Add(new SearchResult(currentWord, node.Data));
        }
        
        foreach (var kvp in node.Children)
        {
            CollectAllWords(kvp.Value, currentWord + kvp.Key, results);
        }
    }
}

/// <summary>
/// 검색 결과 항목
/// </summary>
public record SearchResult(
    string DisplayText,    // 표시할 텍스트
    object Data            // 실제 데이터 (Artifact 또는 Slab)
);

/// <summary>
/// 검색 자동완성 서비스
/// </summary>
public class SearchCompleter
{
    private readonly TrieNode _artifactTrie = new();
    private readonly TrieNode _slabTrie = new();
    
    /// <summary>
    /// 아티팩트 데이터로 인덱스 구축
    /// </summary>
    public void BuildArtifactIndex(IReadOnlyList<Artifact> artifacts)
    {
        foreach (var artifact in artifacts)
        {
            _artifactTrie.Insert(artifact.Name, artifact);
        }
    }
    
    /// <summary>
    /// 석판 데이터로 인덱스 구축
    /// </summary>
    public void BuildSlabIndex(IReadOnlyList<Slab> slabs)
    {
        foreach (var slab in slabs)
        {
            _slabTrie.Insert(slab.Name, slab);
        }
    }
    
    /// <summary>
    /// 접두사로 시작하는 항목 검색
    /// </summary>
    /// <param name="prefix">검색어</param>
    /// <param name="includeArtifacts">아티팩트 포함 여부</param>
    /// <param name="includeSlabs">석판 포함 여부</param>
    /// <param name="maxResults">최대 결과 개수</param>
    public List<SearchResult> GetSuggestions(
        string prefix, 
        bool includeArtifacts = true, 
        bool includeSlabs = true,
        int maxResults = 10)
    {
        if (string.IsNullOrEmpty(prefix))
            return new List<SearchResult>();
        
        var results = new List<SearchResult>();
        
        if (includeArtifacts)
            results.AddRange(_artifactTrie.FindPrefix(prefix));
        
        if (includeSlabs)
            results.AddRange(_slabTrie.FindPrefix(prefix));
        
        return results
            .OrderBy(r => r.DisplayText)
            .Take(maxResults)
            .ToList();
    }
    
    /// <summary>
    /// 정확한 항목 검색 (대소문자 무시)
    /// </summary>
    public object? FindExact(string name, bool searchArtifacts = true, bool searchSlabs = true)
    {
        var lowerName = name.ToLower();
        
        if (searchArtifacts)
        {
            var node = _artifactTrie;
            foreach (var c in lowerName)
            {
                if (!node.Children.ContainsKey(c))
                    return null;
                node = node.Children[c];
            }
            if (node.IsEndOfWord)
                return node.Data;
        }
        
        if (searchSlabs)
        {
            var node = _slabTrie;
            foreach (var c in lowerName)
            {
                if (!node.Children.ContainsKey(c))
                    return null;
                node = node.Children[c];
            }
            if (node.IsEndOfWord)
                return node.Data;
        }
        
        return null;
    }
}
