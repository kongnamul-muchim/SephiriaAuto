# 세피리아 인벤토리 최적화 도구

세피리아 인벤토리 시뮬레이터의 **최적 배치 자동 탐색 도구**입니다.

아티팩트와 석판을 인벤토리에 최적의 방식으로 배치하여 최대 점수를 찾는 것을 목표로 합니다.

---

## 🎯 주요 기능

### 1. 검색 및 추가
- **자동완성 검색**: Trie 기반 빠른 검색
- **아티팩트/석판 필터**: 유형별 필터링
- **키보드 단축키**: 엔터 (추가), ESC (취소), ↑↓ (네비게이션)

### 2. 인벤토리 관리
- **기본 크기**: 6×4 (24 슬롯)
- **확장 가능**: 최대 6×8 (48 슬롯)
- **시각적 표시**: 아티팩트/석판 색상 구분

### 3. 최적화 모드

| 모드 | 설명 | 소요시간 | 알고리즘 |
|------|------|----------|----------|
| **⚡ 빠른 탐색** | 실용적인 수준의 좋은 해 | ~1 분 | 유전 알고리즘 |
| **🔍 완전 탐색** | 이론상 최고의 해 | 무제한 | 백트래킹 + 그리디 |

### 4. 병렬 처리
- **Multi-core 지원**: `Parallel.For` 활용
- **ObjectPool**: 메모리 최적화
- **GC 최소화**: 객체 재사용

---

## 🚀 빠른 시작

### 1. 시스템 요구사항
- **.NET 8.0 SDK** 이상
- **Windows 10/11** (WPF 전용)
- **RAM**: 4GB 이상 권장

### 2. 실행 방법

```bash
# 프로젝트 복제
git clone <repository-url>
cd SephiriaAuto

# 빌드
dotnet build SephiriaOptimizer/SephiriaOptimizer.csproj

# 실행
dotnet run --project SephiriaOptimizer/SephiriaOptimizer.csproj
```

또는 Visual Studio 2022 에서 `SephiriaOptimizer.sln` 을 열고 `F5` 로 실행.

---

## 📁 프로젝트 구조

```
SephiriaAuto/
├── SephiriaOptimizer/           # 메인 WPF 애플리케이션
│   ├── Algorithms/              # 최적화 알고리즘
│   │   ├── GeneticAlgorithmOptimizer.cs
│   │   ├── ParallelGeneticAlgorithmOptimizer.cs
│   │   ├── BacktrackingOptimizer.cs
│   │   └── OptimizerService.cs
│   ├── Models/                  # 데이터 모델
│   │   ├── Artifact.cs
│   │   ├── Slab.cs
│   │   └── InventoryState.cs
│   ├── ViewModels/              # MVVM ViewModel
│   │   ├── MainViewModel.cs
│   │   └── SearchViewModel.cs
│   ├── Views/                   # WPF UserControl
│   │   ├── SearchBox.xaml
│   │   └── InventoryGrid.xaml
│   ├── Services/                # 비즈니스 로직
│   │   ├── CsvDataLoader.cs
│   │   └── InventoryScoreCalculator.cs
│   ├── Utils/                   # 유틸리티
│   │   ├── SlotMath.cs
│   │   ├── SearchCompleter.cs
│   │   └── ObjectPool.cs
│   └── Converters/              # WPF 컨버터
│       └── InverseBoolConverter.cs
├── SephiriaOptimizer.Tests/     # 단위 테스트
│   ├── Models/
│   ├── Services/
│   ├── Algorithms/
│   ├── Utils/
│   ├── Integration/
│   └── Performance/
├── docs/                        # 문서
│   ├── 인벤토리_최적화_계획.md
│   └── Agent.md
└── *.csv                        # 데이터 파일
```

---

## 🧪 테스트

### 단위 테스트 실행

```bash
dotnet test SephiriaOptimizer.Tests/SephiriaOptimizer.Tests.csproj
```

### 테스트 커버리지

| 카테고리 | 테스트 수 | 상태 |
|----------|-----------|------|
| Models | 6 | ✅ 통과 |
| Services | 12 | ✅ 통과 |
| Utils | 13 | ✅ 통과 |
| Algorithms | 7 | ✅ 통과 |
| Integration | 5 | ✅ 통과 |
| Performance | 4 | ✅ 통과 |
| **총계** | **47** | **✅ 모두 통과** |

---

## 📊 성능 벤치마크

| 작업 | 소요시간 |
|------|----------|
| ScoreCalculator (1000 회) | < 100ms |
| InventoryState.Clone (10000 회) | < 500ms |
| SlotMath 계산 (100000 회) | < 100ms |
| GeneticAlgorithm (100 세대) | < 30 초 |
| ParallelGeneticAlgorithm (150 세대) | < 45 초 |

---

## 🔧 기술 스택

| 카테고리 | 기술 |
|----------|------|
| **언어** | C# 12 |
| **프레임워크** | .NET 8.0 |
| **GUI** | WPF |
| **MVVM** | CommunityToolkit.MVVM 8.4 |
| **테스트** | xUnit 2.5 |
| **목킹** | Moq 4.20 |

---

## 🎮 사용 가이드

### 1. 아티팩트/석판 추가

1. 검색창에 이름 입력 (자동완성 표시)
2. 엔터 키로 인벤토리에 추가
3. 또는 마우스로 항목 선택 후 '추가' 버튼 클릭

### 2. 최적화 실행

1. **⚡ 빠른 탐색**: 약 1 분 내 결과 필요 시
2. **🔍 완전 탐색**: 최고의 결과 필요 시 (시간 제한 없음)

### 3. 결과 확인

- **최고점**: 최적화된 배치의 총점
- **시간**: 소요된 계산 시간
- **세대**: 유전 알고리즘의 진화 세대 수

---

## 📝 데이터 형식

### 아티팩트 CSV

```csv
이름,최대레벨,고유,제약
간이 계약서,4,TRUE,FALSE
강화 포션 뚜껑,0,TRUE,FALSE
```

### 석판 CSV

```csv
석판ID,석판이름,효과맵,회전가능,활성화조건
Dry,건조,(-1,0):+1;(1,0):+1,X,
Favor,선의,(0,-1):+1;(0,1):+1,X,[위치] 최하단
```

---

## 🤝 기여

이슈 및 PR 환영합니다!

### 개발 환경 설정

```bash
# .NET 8.0 SDK 설치
# https://dotnet.microsoft.com/download

# 저장소 복제
git clone <repository-url>
cd SephiriaAuto

# 의존성 복원
dotnet restore

# 빌드
dotnet build

# 테스트 실행
dotnet test
```

---

## 📄 라이선스

이 프로젝트는 학습 및 연구 목적으로 개발되었습니다.

---

## 📞 연락처

- **이슈 트래커**: GitHub Issues
- **문서**: `docs/` 폴더 참조

---

**마지막 업데이트**: 2026-04-06  
**버전**: 0.1.0
