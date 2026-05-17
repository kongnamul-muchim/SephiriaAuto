using System.IO;

namespace SephiriaOptimizer.Utils;

/// <summary>
/// 통합 로깅 유틸리티 (정적 클래스)
/// Run/logs/ 폴더에 debug.log 파일로 기록
/// </summary>
public static class Logger
{
    private static readonly string _logDir;
    private static readonly string _logFile;

    static Logger()
    {
        _logDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "logs");
        try
        {
            Directory.CreateDirectory(_logDir);
        }
        catch
        {
            // 로그 폴더 생성 실패 시 기본 경로 사용
        }
        _logFile = Path.Combine(_logDir, "debug.log");
    }

    /// <summary>로그 파일 전체 경로</summary>
    public static string LogFilePath => _logFile;

    /// <summary>INFO 레벨 로그</summary>
    public static void Info(string message) => Write("INFO", message);

    /// <summary>WARN 레벨 로그</summary>
    public static void Warn(string message) => Write("WARN", message);

    /// <summary>ERROR 레벨 로그 (메시지 + 예외)</summary>
    public static void Error(string message, Exception? ex = null)
    {
        if (ex != null)
            Write("ERROR", $"{message} | {ex.GetType().Name}: {ex.Message}");
        else
            Write("ERROR", message);
    }

    /// <summary>ERROR 레벨 로그 (예외 전체 스택추적)</summary>
    public static void ErrorWithStackTrace(string message, Exception ex)
    {
        Write("ERROR", $"{message}");
        Write("ERROR", $"  Exception: {ex.GetType().Name}: {ex.Message}");
        Write("ERROR", $"  StackTrace: {ex.StackTrace}");
        if (ex.InnerException != null)
        {
            Write("ERROR", $"  InnerException: {ex.InnerException.GetType().Name}: {ex.InnerException.Message}");
        }
    }

    private static void Write(string level, string message)
    {
        try
        {
            var line = $"[{DateTime.Now:HH:mm:ss}] [{level}] {message}";
            File.AppendAllText(_logFile, line + "\n");
            System.Diagnostics.Debug.WriteLine(line);
        }
        catch
        {
            // 로그 자체가 실패해도 앱에 영향 없도록
        }
    }
}
