using System.Collections;
using System.Windows;
using System.Windows.Controls;

namespace SephiriaOptimizer.Views;

public partial class InventoryGrid : UserControl
{
private void Log(string message)
    {
        try
        {
            var logPath = System.IO.Path.Combine(
                AppDomain.CurrentDomain.BaseDirectory,
                "debug.log");
            System.IO.File.AppendAllText(logPath, $"[{System.DateTime.Now:HH:mm:ss}] {message}\n");
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Log failed: {ex.Message}");
        }
    }

public InventoryGrid()
    {
        InitializeComponent();
        Log($"InventoryGrid 생성됨");
    }
}
