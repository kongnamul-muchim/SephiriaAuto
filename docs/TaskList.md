# 세피리아 인벤토리 최적화 - 문제점 수정 Task List

**생성일**: 2026-04-07  
**업데이트**: 2026-04-07 (모든 작업 완료)  
**상태**: ✅ 완료

---

## 🔴 Critical (즉시 수정 필요)

| # | 문제 | 상태 |
|---|------|------|
| 1 | App.xaml.cs 중괄호 오류 (컴파일 에러) | ✅ 완료 |
| 2 | InventoryGrid.xaml.cs 중괄호 오류 (컴파일 에러) | ✅ 완료 |
| 3 | 유전 알고리즘 교차 로직 - 아이템 중복 배치 | ✅ 완료 |
| 4 | DI 원칙 위반 - 직접 객체 생성 | ✅ 완료 |
| 5 | 석판 활성화 조건 체크 미구현 | ✅ 완료 |

---

## 🟠 High (높은 우선순위)

| # | 문제 | 상태 |
|---|------|------|
| 6 | App.xaml StartupUri 충돌 | ✅ 완료 |
| 7 | MainWindow.xaml 바인딩 누락 | ✅ 완료 |
| 8 | 유전 알고리즘 평가 - 병렬 처리 미사용 | ✅ 완료 |
| 9 | 인덱스 OutOfRange 가능성 | ✅ 완료 |
| 10 | Log 경로 null 가능 | ✅ 완료 |
| 11 | 예외 무시 (catch {}) | ✅ 완료 |
| 12 | 백트래킹 순열 제한 | ✅ 완료 |

---

## 🟡 Medium (중간 우선순위)

| # | 문제 | 상태 |
|---|------|------|
| 13 | InventoryState Clone 성능 | ✅ 완료 |
| 14 | ObservableCollection 슬롯 Clear/Add | ✅ 완료 |
| 15 | 슬롯 Resize 루프 | ✅ 완료 |
| 16 | 중복 초기화 | ✅ 완료 |
| 17 | InventoryGrid 바인딩 개선 | ✅ 완료 |

---

## 🟢 Low (낮은 우선순위)

| # | 문제 | 상태 |
|---|------|------|
| 18 | Magic Number 사용 | ✅ 완료 |
| 19 | 변수명 혼동 | ✅ 완료 |

---

## 진행 상황

```
[████████████████████] 100% 완료 (19/19)
```

| 상태 | 개수 |
|------|------|
| ⬜ TODO | 0 |
| 🔄 진행 | 0 |
| ✅ 완료 | 19 |
| ⏭️ SKIP | 0 |

---

## 수정 완료 상세 내역

### 🔴 Critical 수정 내역

#### #1, #2 중괄호 오류 수정
```csharp
// 수정 전: 클래스 외부에 중괄호
    }
{
    public static IServiceProvider Services...

// 수정 후: 정상적인 클래스 구조
    public static IServiceProvider Services...
}
```

#### #3 유전 알고리즘 교차 로직 수정
```csharp
// 수정 전: 같은 아이템이 여러 슬롯에 배치될 수 있음
child.SetItem(i, parent1.Slots[i] with { });

// 수정 후: 중복 방지 로직 추가
var placedItems = new HashSet<(ItemType Type, int DataId)>();
// ... 아이템 추출 및 중복 없이 배치
```

#### #4 DI 적용
```csharp
// 수정 전
var calculator = new InventoryScoreCalculator();

// 수정 후
public MainViewModel(IOptimizerService optimizerService, 
                     IScoreCalculator scoreCalculator,
                     SearchViewModel searchViewModel)
```

#### #5 석판 활성화 조건 구현
```csharp
// 추가된 메서드
public bool IsValid(IReadOnlyList<Artifact> artifacts, IReadOnlyList<Slab> slabs)
```

---

### 🟠 High 수정 내역

#### #6 StartupUri 제거
```xml
<!-- 수정 전 -->
<Application StartupUri="MainWindow.xaml" ...>

<!-- 수정 후 -->
<Application x:Class="SephiriaOptimizer.App" ...>
```

#### #7 MainWindow.xaml 바인딩 추가
```xml
<!-- 수정 후 -->
<TextBlock Text="{Binding ItemCountText}"/>
<TextBlock Text="{Binding SlotCountText}"/>
<TextBlock Text="{Binding StatusMessage}"/>
<TextBlock Text="{Binding OptimizationResult}"/>
```

#### #8 병렬 처리
```csharp
// 수정 전
for (int i = 0; i < population.Count; i++) { ... }

// 수정 후
Parallel.For(0, population.Count, new ParallelOptions 
{ 
    MaxDegreeOfParallelism = Environment.ProcessorCount 
}, i => { ... });
```

#### #9 인덱스 예외 처리
```csharp
// 추가된 체크
if (item.DataId >= 0 && item.DataId < _searchViewModel.Artifacts.Count)
{
    var artifact = _searchViewModel.Artifacts[item.DataId];
}
```

---

### 🟡 Medium 수정 내역

#### #13 Clone 성능 개선
```csharp
// 수정 전
Slots = other.Slots.ToArray();

// 수정 후
Slots = new InventoryItem?[other.Slots.Length];
Array.Copy(other.Slots, Slots, other.Slots.Length);
```

#### #14, #15 슬롯 초기화/Resize 개선
```csharp
// 수정 전: 항상 Clear + Add
InventorySlots.Clear();
for (int i = 0; i < count; i++) { InventorySlots.Add(...); }

// 수정 후: 기존 슬롯 재사용
if (InventorySlots.Count == count)
{
    for (int i = 0; i < count; i++)
    {
        InventorySlots[i].Name = "";
        // ...
    }
}
```

---

### 🟢 Low 수정 내역

#### #18 Magic Number → Enum
```csharp
// 수정 전
if (rangePart == "(ALL,0)") return (999, 0);

// 수정 후
public static class SlabEffectCoords
{
    public const int AllColumn = 999;
    public static (int col, int row) ColumnAll => (AllColumn, 0);
}

if (rangePart == "(ALL,0)") return SlabEffectCoords.ColumnAll;
```

#### #19 변수명 혼동 수정
```csharp
// 수정 전
var slabIndex = ...;
var slabItem = ...;
var slab = ...;

// 수정 후
var slotIdx = ...;
var slabInventoryItem = ...;
var slabData = ...;
```

---

## 빌드 및 테스트 결과

```
✅ 빌드 성공
- 오류: 0개
- 경고: 6개 (null 가능 참조 역참조 - minor)

✅ 테스트 통과
- 통과: 59개
- 실패: 0개
- 건너뜀: 0개
```

---

## 요약

| 카테고리 | 수정 전 | 수정 후 |
|----------|---------|---------|
| Critical | 5개 문제 | 0개 문제 |
| High | 7개 문제 | 0개 문제 |
| Medium | 5개 문제 | 0개 문제 |
| Low | 2개 문제 | 0개 문제 |
| **총계** | **19개 문제** | **0개 문제** |

---

**마지막 업데이트**: 2026-04-07  
**최종 상태**: ✅ 모든 작업 완료

> "뭐, 이 정도면... 꽤 괜찮게 됐네. 고생했어."