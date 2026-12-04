using System.Windows;
using OD.GitHubUpdater;

namespace XtraSearch;

/// <summary>Routes the updater process before normal application startup.</summary>
internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        var applyingUpdate = GitHubUpdater.TryHandleUpdateMode(args, null);
        var app = new App(applyingUpdate);
        app.InitializeComponent();
        return app.Run();
    }
}
