# SephiriaOptimizer 코드 리뷰 & 개선 방안

> **검토일**: 2026-05-13  
> **검토 범위**: Algorithms, Models, Services, Utils, Tests 전반  
> **분석자**: AI Code Reviewer

---

## 목차

1. [현재 코드 현황 요약](#1-현재-코드-현황-요약)
2. [핵심 문제점 분석](#2-핵심-문제점-분석)
3. [개선 방안 (3가지)](#3-개선-방안-3가지)
4. [권장 로드맵](#4-권장-로드맵)

---

## 1. 현재 코드 현황 요약

### 프로젝트 구조

```
SephiriaAuto/
├── SephiriaOptimizer/               # 메인 WPF 앱
│   ├── Algorithms/                   # 최적화 알고리즘
│   │   ├── BacktrackingOptimizer.cs         # 백트래킹 완전탐색
│   │   ├── GeneticAlgorithmOptimizer.cs     # 기본 GA (파라미터 기본값)
│   │   ├── GeneticAlgorithmOptimizerBase.cs # GA 공통 베이스 (1135줄)
│   │   ├── ParallelGeneticAlgorithmOptimizer.cs # 병렬 GA
│   │   ├── OptimizerService.cs              # 서비스 인터페이스
│   │   └── OptimizerServiceImpl.cs          # 서비스 구현
│   ├── Models/                       # 도메인 모델
│   ├── Services/                     # 점수 계산, 데이터 로드
│   ├── Utils/                        # 유틸리티
│   └── Views/ViewModels/Converters/ # WPF 관련
├── SephiriaOptimizer.Tests/         # xUnit 테스트
│   ├── Algorithms/                   # GA 관련 테스트만 존재
│   ├── Models/                       # 모델 단위 테스트
│   ├── Services/                     # 점수 계산기 테스트
│   ├── Integration/                  # 통합 테스트
│   └── Performance/                  # 성능 테스트
└── 데이터 파일 (석판_데이터.csv, 아티펙트_데이터.csv)
```

### 기술 스택

- .NET (WPF)
- xUnit (테스트)
- 유전 알고리즘 (GA) 기반 최적화
- 백트래킹 기반 완전탐색 (보조)

---

## 2. 핵심 문제점 분석

### 🔴 CRITICAL - 즉시 수정 필요

#### 2.1 `Random` 인스턴스 Thread-Safety 위반

**위치**: `GeneticAlgorithmOptimizerBase.cs:14`  
**파일**: `ParallelGeneticAlgorithmOptimizer.cs`

```csharp
// 베이스 클래스에서 단일 Random 인스턴스 사용
protected readonly Random Random = new();

// 병렬 GA에서 동시 호출
Parallel.For(0, population.Count, options, i => {
    if (Random.NextDouble() < 0.5) { ... }  // Thread-Safe 하지 않음!
});
```

**영향**: 경합 상태로 인해 난수 품질 저하, 동일한 값 반복, 예측 불가능한 동작 발생 가능. GA의 다양성과 탐색 성능에 직접적 악영향.

---

#### 2.2 `InventoryState.IsValid()` 항상 true 반환

**위치**: `InventoryState.cs:286-291`

```csharp
public bool IsValid(IReadOnlyList<Artifact> artifacts)
{
    return true;  // 모든 검증 무력화!
}
```

**영향**: 고유 아티팩트 중복 등 무효한 상태가 필터링되지 않음. 검증 로직(`HasDuplicateUniqueArtifacts`)은 구현되어 있으나 호출되지 않아 사문화됨. `ParallelGeneticAlgorithmOptimizer`에서도 `IsValid` 호출이 무의미함.

---

#### 2.3 `BacktrackingOptimizer.GetPermutations` 중복 아이템 처리 버그

**위치**: `BacktrackingOptimizer.cs:151`

```csharp
var remaining = items.Where(x => x != item).ToList();
```

값 튜플 `(int, int)`의 `!=` 연산은 값 비교. 동일한 `(artifactId, level)` 쌍이 여러 개 있으면 **하나만 제거하는 것이 아니라 전부 제거**됨. 올바른 로직은 `items.Where((x, i) => i != currentIndex)` 형태여야 함.

---

#### 2.4 진화 루프 내 `Task.Delay(10)` - 인위적 성능 저하

**위치**: `GeneticAlgorithmOptimizerBase.cs:98`

```csharp
await Task.Delay(10, cancellationToken);
```

**영향**: 세대 전환마다 10ms 강제 대기. 초당 최대 100세대로 제한되어 CPU 코어를 활용하지 못함. 취소 토큰 체크는 `ThrowIfCancellationRequested`로 이미 수행 중이므로 이 Delay는 순수한 성능 저하 요소.

**계산**: 150세대 × 10ms = 1.5초 순수 대기 시간. 개체 수가 많을수록 상대적 비중은 작아지지만 의미 없는 오버헤드.

---

#### 2.5 디버그 파일 I/O가 GA 핵심 루프 내에 위치

**위치**: `GeneticAlgorithmOptimizerBase.cs:518-556` (`FillArtifactsByBuff` 메서드 내)

```csharp
var logPath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "debug.log");
System.IO.File.AppendAllText(logPath, $"[...] [열쇠] ...\n");
```

**영향**: 세대마다, 모든 개체마다 디스크 쓰기 발생. GA는 일반적으로 수천~수만 번의 평가를 수행하는데, 모든 평가에서 파일 I/O를 하면 수백 MB의 로그가 생성되고 성능이 급격히 저하됨.

---

### 🟠 MAJOR - 적극적 개선 필요

#### 2.6 `FillArtifactsByBuff` - 525줄 단일 함수

**위치**: `GeneticAlgorithmOptimizerBase.cs:348-863`

- **525줄**의 단일 메서드
- 내부에 **3개의 거의 동일한 분기 블록** 존재 (hasIgnoreSlab × hasConstrainedArtifact 조합)
- 각 블록은 70-80줄씩 중복 코드
- 특수 아티팩트 처리(하얀 종이, 차가운 자물쇠, 캘세더니 열쇠), IGNORE 처리, 제약 조건 처리가 모두 한 함수에 혼재

**영향**: 가독성 극도로 낮음, 수정 시 3군데 동시 수정 필요, 버그 발생 확률 높음, 테스트 불가능.

---

#### 2.7 `GetTargetSlotIndices`가 3번 중복 구현

**위치**:
1. `GeneticAlgorithmOptimizerBase.cs:1089-1134`
2. `InventoryState.cs:232-281`
3. `InventoryScoreCalculator.cs:191-244`

동일한 슬롯 인덱스 계산 로직이 세 군데에 복사-붙여넣기 되어 있음. 수정이 필요하면 3군데 전부 수정해야 함.

---

#### 2.8 `ObjectPool` 미사용

**위치**: `Utils/ObjectPool.cs` (전체 파일)

`ObjectPool<T>`와 `PoolablePool<T>` 클래스가 구현되어 있으나 어디에서도 사용되지 않음. GA는 수많은 `InventoryState` 객체를 생성/폐기하므로 객체 풀링이 큰 효과를 볼 수 있음에도 적용되지 않음.

---

### 🟡 MINOR - 점진적 개선 권장

#### 2.9 테스트 커버리지 부족

| 컴포넌트 | 테스트 유무 | 비고 |
|---------|:---------:|------|
| `GeneticAlgorithmOptimizer` | ✅ | 기본 테스트만 존재 (3개) |
| `ParallelGeneticAlgorithmOptimizer` | ✅ | 최소 테스트 (2개) |
| `BacktrackingOptimizer` | ❌ | **테스트 없음** |
| `OptimizerService` | ❌ | **테스트 없음** |
| `CsvDataLoader` | ❌ | **테스트 없음** |
| `FillArtifactsByBuff` | ❌ | **테스트 없음** (단위 테스트 불가능 구조) |
| `InventoryScoreCalculator` | ✅ | 비교적 잘 커버됨 |
| `SearchCompleter` | ❌ | 통합 테스트에 일부 포함 |

---

#### 2.10 하드코딩된 파일 경로

**위치**: `IntegrationTests.cs:22-24`

```csharp
var basePath = @"C:\Users\user\OneDrive\Desktop\SephiriaAuto";
```

다른 환경에서 테스트 실행 불가. CI/CD 파이프라인 구축 불가.

---

#### 2.11 백트래킹 최적화의 500개 조합 제한

**위치**: `BacktrackingOptimizer.cs:116`

```csharp
foreach (var perm in perms.Take(500))
```

아이템 수가 늘어나면 순열 공간이 기하급수적으로 증가하는데 500개로 자르면 탐색 범위가 극도로 제한됨. `prunedCount`는 추적만 하고 사용하지 않음.

---

## 3. 개선 방안 (3가지)

아래는 각기 다른 접근 방식의 개선 방안입니다. 팀의 상황과 우선순위에 따라 선택할 수 있습니다.

---

### 방안 A: 🏗️ 구조 리팩토링 중심 (추천)

**목표**: 코드 품질 개선과 유지보수성 확보에 중점

#### 주요 작업

| 순위 | 작업 | 예상 난이도 | 효과 |
|:---:|------|:----------:|:----:|
| 1 | `FillArtifactsByBuff` 리팩토링 - 3개 분기 통합 | 중 | 유지보수성 ↑↑ |
| 2 | `GetTargetSlotIndices` 중복 제거 → `SlotMath`로 이동 | 하 | 중복 제거 |
| 3 | `InventoryState.IsValid` 실제 검증 로직 복구 | 하 | 정확성 ↑ |
| 4 | `Random` → `ThreadLocal<Random>` 교체 | 하 | 안정성 ↑ |
| 5 | `Task.Delay(10)` 제거 | 하 | 성능 ↑↑ |
| 6 | 파일 I/O 제거 (조건부 컴파일 또는 메모리 로깅) | 하 | 성능 ↑ |
| 7 | `BacktrackingOptimizer.GetPermutations` 버그 수정 | 하 | 정확성 ↑ |
| 8 | 하드코딩 경로 제거 | 하 | 이식성 ↑ |
| 9 | 누락 테스트 추가 (Backtracking, CsvDataLoader, OptimizerService) | 중 | 신뢰성 ↑ |
| 10 | `ObjectPool`을 GA 파이프라인에 적용 | 중 | GC 부하 ↓ |

#### 예상 결과

- **버그**: 5개 이상 수정
- **중복 코드**: ~200줄 이상 제거
- **성능**: GA 속도 2~5배 향상 (Delay 제거 + 파일 I/O 제거)
- **테스트 커버리지**: 30% → 60%+

#### 리팩토링 후 `FillArtifactsByBuff` 예상 구조

```csharp
private bool FillArtifactsByBuff(
    InventoryState individual,
    List<InventoryItem> artifacts2Place,
    IReadOnlyList<Artifact> artifactDefs,
    IReadOnlyList<Slab> slabs,
    List<int> availableSlots,
    List<int> priorityArtifactIds)
{
    // 1. 버프 맵 계산 (변경 없음)
    var (buffMap, ignoreSlots) = CalculateBuffMap(individual, artifactDefs, slabs, availableSlots);
    
    // 2. 특수 아티팩트 배치 (하얀종이 → 자물쇠 → 열쇠)
    var placedSpecial = PlaceSpecialArtifacts(individual, artifacts2Place, artifactDefs, buffMap, ref availableSlots);
    
    // 3. 일반/제약/우선 아티팩트 배치 (IGNORE 고려)
    PlaceRemainingArtifacts(individual, artifacts2Place, artifactDefs, buffMap, ignoreSlots, 
                           availableSlots, priorityArtifactIds, placedSpecial);
    
    return ignoreSlots.Count > 0 && !HasConstrainedArtifact(artifacts2Place, artifactDefs);
}
```

---

### 방안 B: 🚀 성능 최적화 중심

**목표**: GA 실행 속도와 최적화 품질 극대화

#### 주요 작업

| 순위 | 작업 | 예상 난이도 | 효과 |
|:---:|------|:----------:|:----:|
| 1 | `Task.Delay(10)` 제거 + 세대 진행률 보고 최적화 | 하 | GA 속도 2~10배 |
| 2 | 파일 I/O 완전 제거 | 하 | 추가 속도 향상 |
| 3 | `ObjectPool`을 `InventoryState`에 적용 | 중 | GC暂停 ↓ |
| 4 | `ParallelGeneticAlgorithm`의 `Parallel.For` 최적화 (청크 분할) | 중 | 병렬 효율 ↑ |
| 5 | 점수 계산 캐싱 도입 (동일 상태 재계산 방지) | 중 | 중복 계산 제거 |
| 6 | `Random` → `ThreadLocal<Random>` + `Xoshiro256` (고성능 PRNG) | 중 | 난수 품질 + 속도 |
| 7 | Tournament 크기 동적 조정 (초기: 작게 → 후기: 크게) | 중 | 수렴 속도 ↑ |
| 8 | 인구 다양성 메트릭 도입 (조기 수렴 방지) | 중 | 최적화 품질 ↑ |

#### 핵심 변경: 점수 계산 캐싱

```csharp
// InventoryScoreCalculator에 캐싱 도입
public class CachedScoreCalculator : IScoreCalculator
{
    private readonly IScoreCalculator _inner;
    private readonly Dictionary<int, double> _cache = new();
    private int _cacheHits = 0;
    private int _cacheMisses = 0;
    
    public double Calculate(InventoryState inventory, ...)
    {
        var hash = ComputeStateHash(inventory);
        if (_cache.TryGetValue(hash, out var cached))
        {
            _cacheHits++;
            return cached;
        }
        
        _cacheMisses++;
        var score = _inner.Calculate(inventory, artifacts, slabs);
        _cache[hash] = score;
        return score;
    }
}
```

#### 예상 결과

- **GA 속도**: 5~20배 향상
- **동일 점수 재계산**: 30~60% 감소 (캐싱 효과)
- **최종 점수**: 5~15% 향상 (더 많은 세대 탐색 가능)
- **GC 부담**: 50% 이상 감소

---

### 방안 C: 🎯 알고리즘 고도화 중심

**목표**: 최적화 알고리즘 자체의 탐색 능력 개선

#### 주요 작업

| 순위 | 작업 | 예상 난이도 | 효과 |
|:---:|------|:----------:|:----:|
| 1 | **섬 모델 GA (Island GA)** 도입 | 상 | 다양성 ↑, 조기 수렴 방지 |
| 2 | **적응형 파라미터 제어** (돌연변이율/교차율 동적 조정) | 중 | 수렴 속도 + 품질 |
| 3 | **지역 최적화 휴리스틱** (석판 위치 스왑, 그리디 향상) | 중 | 정밀 탐색 ↑ |
| 4 | **다중 목적 최적화** (점수 + 다양성 + 제약 만족도) | 상 | 균형 잡힌 해 |
| 5 | 백트래킹에 **분기 한정(Branch and Bound)** 도입 | 상 | 완전탐색 효율화 |
| 6 | **유전자 프로그래밍(GP)** 도입 검토 | 상 | 장기적 |

#### 섬 모델 GA 구조

```
┌──────────┐   ┌──────────┐   ┌──────────┐
│ Island 1 │   │ Island 2 │   │ Island 3 │
│ Pop: 100 │   │ Pop: 100 │   │ Pop: 100 │
│ GA 기본  │   │ GA 공격적│   │ GA 보수적│
└────┬─────┘   └────┬─────┘   └────┬─────┘
     │              │              │
     └──────────────┼──────────────┘
                    │
           ┌────────┴────────┐
           │  Migration      │
           │  (n세대마다 교환)│
           └─────────────────┘
```

#### 적응형 파라미터 제어 예시

```csharp
protected override double MutationRate {
    get {
        // 다양성 높으면 ↓, 수렴 징후면 ↑
        double diversity = CalculateDiversity();
        double targetRate = diversity < 0.1 ? 0.3 : 0.05;
        return Lerp(_currentMutationRate, targetRate, 0.1);
    }
}

protected override int TournamentSize {
    get {
        // 초기: 작게(다양성), 후기: 크게(압력)
        double progress = (double)generation / MaxGenerations;
        return 2 + (int)(progress * 4);  // 2 → 6
    }
}
```

#### 예상 결과

- **최적화 품질**: 10~30% 향상 (섬 모델 + 적응형 파라미터)
- **조기 수렴**: 크게 감소
- **복잡도**: 중간~높음 (구현 복잡성 증가)
- **실행 시간**: 섬 모델로 인해 약간 증가하나 품질 대비 효율적

---

## 4. 권장 로드맵

### 단기 (1~2주) - 방안 A 위주

| 주차 | 작업 |
|:---:|------|
| 1 | `Random` → `ThreadLocal<Random>` 교체 |
| 1 | `Task.Delay(10)` 제거 |
| 1 | 파일 I/O 제거 (메모리 로깅 or #if DEBUG) |
| 1 | `BacktrackingOptimizer.GetPermutations` 버그 수정 |
| 1 | `InventoryState.IsValid` 복구 |
| 2 | 하드코딩 경로 제거 |
| 2 | `GetTargetSlotIndices` 중복 제거 |
| 2 | `FillArtifactsByBuff` 3개 분기 통합 시작 |

### 중기 (3~4주) - 방안 A + B 혼합

| 주차 | 작업 |
|:---:|------|
| 3 | `FillArtifactsByBuff` 완전 리팩토링 |
| 3 | `ObjectPool` GA 적용 |
| 3 | 점수 계산 캐싱 도입 |
| 4 | 누락 테스트 추가 |
| 4 | `ParallelGeneticAlgorithm` 병렬 효율 개선 |

### 장기 (5주~) - 방안 C 추가

| 주차 | 작업 |
|:---:|------|
| 5 | 적응형 파라미터 제어 도입 |
| 6 | 섬 모델 GA 파일럿 구현 |
| 7 | 벤치마킹 및 튜닝 |
| 8~ | 다중 목적 최적화 연구 |

---

## 요약: 영향도 vs 난이도 매트릭스

```
난이도 ↓ / 효과 ↑                    난이도 ↑ / 효과 ↑
────────────────────────────────────────────────────
  ● Task.Delay 제거                   ● Island GA
  ● Random Thread-Safe                ● 다중 목적 최적화
  ● IsValid 복구                      ● Branch and Bound
  ● 파일 I/O 제거                     ● 적응형 파라미터
  ● GetPermutations 버그 수정         
  ● GetTargetSlotIndices 중복 제거    
────────────────────────────────────────────────────
  ● 하드코딩 경로 제거                ● ObjectPool 도입
  ● 테스트 추가                       ● 점수 계산 캐싱
                                      ● FillArtifactsByBuff 리팩토링

난이도 ↓ / 효과 ↓                    난이도 ↑ / 효과 ↓
```

**가장 빠른 효과를 보려면**: 방안 A의 1-6번 우선 처리 (1주일 이내)
**장기적 개선**: 방안 C로 알고리즘 고도화

---

*이 문서는 AI 코드 리뷰 결과를 기반으로 작성되었습니다.*  
*실제 적용 전 팀 내 검토를 권장합니다.*
