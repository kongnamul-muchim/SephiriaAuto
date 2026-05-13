namespace SephiriaOptimizer.Tests;

/// <summary>
/// 테스트 데이터 파일(CSV) 경로를 찾는 헬퍼 클래스
/// 하드코딩된 절대 경로 대신 사용하여 이식성 확보
/// </summary>
public static class TestDataHelper
{
    private static string? _cachedPath;

    /// <summary>
    /// 솔루션 루트 디렉토리(CSV 파일이 있는 위치)를 찾습니다.
    /// 우선순위:
    /// 1. SEPHIRIA_DATA_PATH 환경 변수
    /// 2. 테스트 어셈블리 위치에서 상위로 탐색 (SephiriaAuto 폴더 찾을 때까지)
    /// </summary>
    public static string FindSolutionRoot()
    {
        if (_cachedPath != null)
            return _cachedPath;

        // 1. 환경 변수 확인
        var envPath = Environment.GetEnvironmentVariable("SEPHIRIA_DATA_PATH");
        if (!string.IsNullOrEmpty(envPath) && Directory.Exists(envPath))
        {
            _cachedPath = envPath;
            return envPath;
        }

        // 2. 현재 디렉토리와 상위 디렉토리에서 CSV 파일 탐색
        var searchDir = AppContext.BaseDirectory;
        for (int i = 0; i < 10; i++) // 최대 10단계 상위 탐색
        {
            if (File.Exists(Path.Combine(searchDir, "아티펙트_데이터.csv")))
            {
                _cachedPath = searchDir;
                return searchDir;
            }

            var parent = Directory.GetParent(searchDir);
            if (parent == null) break;
            searchDir = parent.FullName;
        }

        // 3. 마지막 시도: 현재 작업 디렉토리
        var cwd = Directory.GetCurrentDirectory();
        if (File.Exists(Path.Combine(cwd, "아티펙트_데이터.csv")))
        {
            _cachedPath = cwd;
            return cwd;
        }

        // 찾을 수 없으면 예외 발생 (명확한 메시지)
        throw new DirectoryNotFoundException(
            "CSV 데이터 파일(아티펙트_데이터.csv, 석판_데이터.csv)을 찾을 수 없습니다. " +
            "SEPHIRIA_DATA_PATH 환경 변수를 설정하거나, " +
            "현재 디렉토리나 상위 디렉토리에 CSV 파일이 있는지 확인하세요.");
    }
}
