namespace ChatClient;

static class Program
{
    /// <summary>The entry point of the Windows Forms application.</summary>
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
    }
}
