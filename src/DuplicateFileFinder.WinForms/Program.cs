namespace DuplicateFileFinder.WinForms;

/// <summary>
/// Windows Forms 应用入口。
/// </summary>
internal static class Program
{
    /// <summary>
    /// 初始化 Windows Forms 并打开主窗体。
    /// </summary>
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
    }
}
