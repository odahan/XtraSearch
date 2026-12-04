using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OD.GitHubUpdater;

namespace XtraSearch;

/// <summary>Tracks the update candidate, consent, and progress displayed by the update dialog.</summary>
internal sealed partial class UpdateViewModel(Func<bool>? canRestart = null) : ObservableObject
{
    private readonly GitHubUpdater updater = new(new UpdateOptions
    {
        Owner = "odahan",
        Repository = "XtraSearch",
        AssetName = "XtraSearch.exe",
    });

    private UpdateInfo? candidate;
    private CancellationTokenSource? operation;

    [ObservableProperty] private string status = "Checking for updates…";
    [ObservableProperty] private string versionDetails = string.Empty;
    [ObservableProperty] private bool isBusy;
    [ObservableProperty] private bool isIndeterminate;
    [ObservableProperty] private double percentDownloaded;
    [ObservableProperty] private bool hasOffer;
    [ObservableProperty] private bool canDismiss = true;
    [ObservableProperty] private string dismissLabel = "Close";

    internal bool ReadyToRestart { get; private set; }

    /// <summary>Checks for the latest eligible release and populates the dialog when available.</summary>
    internal async Task<bool> CheckAsync(bool manual, CancellationToken lifetime = default)
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(lifetime);
        BeginOperation(cancellation);
        try
        {
            var result = await updater.CheckAsync(force: manual, cancellationToken: cancellation.Token);
            if (result.Update is { } update)
            {
                candidate = update;
                VersionDetails = $"Installed: {FormatVersion(update.CurrentVersion)}   •   " +
                                 $"Available: {FormatVersion(update.RemoteVersion)}   •   " +
                                 $"{update.AssetSize / 1048576d:N1} MB";
                HasOffer = true;
                Status = "A new version is available.";
                return true;
            }

            Status = result.Status switch
            {
                CheckStatus.UpToDate => "No update is available.",
                CheckStatus.Failed => result.Diagnostic?.Message ?? "Could not check for updates.",
                _ => "The next automatic check is not due yet.",
            };
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            Status = "Update check canceled.";
        }
        finally
        {
            EndOperation();
        }

        return false;
    }

    /// <summary>Downloads and verifies the selected release after the user consents.</summary>
    [RelayCommand]
    private async Task InstallAsync()
    {
        if (candidate is not { } update || IsBusy || canRestart is null)
            return;

        using var cancellation = new CancellationTokenSource();
        BeginOperation(cancellation);
        PercentDownloaded = 0;
        Status = "Downloading update…";
        var progress = new Progress<long>(bytes =>
        {
            if (operation != cancellation || cancellation.IsCancellationRequested)
                return;
            PercentDownloaded = Math.Clamp(100d * bytes / update.AssetSize, 0, 100);
            IsIndeterminate = bytes >= update.AssetSize;
            if (IsIndeterminate)
                Status = "Verifying update…";
        });

        try
        {
            var result = await updater.InstallAsync(update, canRestart, progress, cancellation.Token);
            ReadyToRestart = result.Status == InstallStatus.ReadyToExit;
            Status = result.Status switch
            {
                InstallStatus.ReadyToExit => "Installing update and restarting XtraSearch…",
                InstallStatus.Cancelled when cancellation.IsCancellationRequested => "Download canceled.",
                InstallStatus.Cancelled => "A search is running. Close this dialog and finish or stop the search before trying again.",
                _ => result.Diagnostic?.Message ?? "The update could not be prepared.",
            };
        }
        finally
        {
            EndOperation();
        }
    }

    /// <summary>Displays the wait and any error in the standalone updater process.</summary>
    internal async Task<int> ApplyAsync()
    {
        Status = "Installing update and restarting XtraSearch…";
        IsBusy = true;
        IsIndeterminate = true;
        CanDismiss = false;
        var diagnostic = await Task.Run(() => GitHubUpdater.ApplyUpdateModeAsync(showFailureMessage: false));
        if (diagnostic is null)
            return 0;

        Status = diagnostic.Message;
        EndOperation();
        return 1;
    }

    [RelayCommand]
    private void OpenReleaseNotes()
    {
        if (candidate is not { } update)
            return;

        try
        {
            using var process = Process.Start(new ProcessStartInfo(update.ReleaseUrl.AbsoluteUri)
            {
                UseShellExecute = true,
            });
        }
        catch (System.ComponentModel.Win32Exception)
        {
            Status = "Could not open the release notes in your browser.";
        }
    }

    /// <summary>Requests cancellation while leaving the dialog visible until the operation ends.</summary>
    internal void Cancel()
    {
        if (operation is null)
            return;
        CanDismiss = false;
        IsIndeterminate = true;
        Status = "Canceling…";
        operation.Cancel();
    }

    private void BeginOperation(CancellationTokenSource cancellation)
    {
        operation = cancellation;
        IsBusy = true;
        IsIndeterminate = true;
        DismissLabel = "Cancel";
    }

    private void EndOperation()
    {
        operation = null;
        CanDismiss = true;
        IsBusy = false;
        DismissLabel = HasOffer ? "Later" : "Close";
    }

    private static string FormatVersion(Version version) => version.ToString(version.Revision > 0 ? 4 : 3);
}
