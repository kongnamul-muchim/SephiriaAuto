namespace SephiriaOptimizer.Services;

/// <summary>
/// 다이얼로그 서비스 인터페이스 (MVVM에서 ViewModel이 MessageBox를 직접 호출하지 않도록 함)
/// </summary>
public interface IDialogService
{
    /// <summary>정보 메시지 표시</summary>
    void ShowInfo(string message, string title = "알림");

    /// <summary>경고 메시지 표시</summary>
    void ShowWarning(string message, string title = "경고");

    /// <summary>오류 메시지 표시</summary>
    void ShowError(string message, string title = "오류");

    /// <summary>확인/취소 선택 다이얼로그</summary>
    bool ShowConfirm(string message, string title = "확인");
}
