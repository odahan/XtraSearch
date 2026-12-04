using System.ComponentModel;
using System.Windows;
using System.Windows.Input;

namespace XtraSearch;

/// <summary>Hosts the themed update flow in the application and in the auxiliary process.</summary>
public partial class UpdateDialog : Window
{
    private readonly UpdateViewModel model;

    internal UpdateDialog(UpdateViewModel model)
    {
        this.model = model;
        InitializeComponent();
        DataContext = model;
        SourceInitialized += (_, _) => MainWindow.EnableDarkTitleBar(this);
    }

    /// <summary>Starts a manual check after the modal window has opened.</summary>
    internal void CheckOnLoad()
    {
        Loaded += CheckOnFirstLoad;
    }

    private async void CheckOnFirstLoad(object sender, RoutedEventArgs e)
    {
        Loaded -= CheckOnFirstLoad;
        await model.CheckAsync(manual: true);
    }

    /// <summary>Applies the prepared update with a visible wait in the auxiliary process.</summary>
    internal async Task ApplyAsync()
    {
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        var application = model.ApplyAsync();
        Show();
        var result = await application;
        if (result == 0)
            Application.Current.Shutdown();
        else
            Closed += (_, _) => Application.Current.Shutdown(result);
    }

    private async void OnInstall(object sender, RoutedEventArgs e)
    {
        await model.InstallCommand.ExecuteAsync(null);
        if (model.ReadyToRestart)
            DialogResult = true;
    }

    private void OnDismiss(object sender, RoutedEventArgs e) => Close();

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            Close();
        }
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (model.IsBusy)
        {
            e.Cancel = true;
            model.Cancel();
        }
    }
}
