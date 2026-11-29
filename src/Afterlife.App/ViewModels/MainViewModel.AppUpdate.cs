namespace Afterlife.App.ViewModels;

/// <summary>The check for a newer AFTERLIFE: the NEW VERSION mark at the top binds here, the check at start begins here.</summary>
public sealed partial class MainViewModel
{
    public AppUpdateVm AppUpdate => AppUpdateVm.Shared;

    /// <summary>Runs beside the rest of the start; the result only shows the mark, nothing waits for it.</summary>
    private void StartAppUpdateCheck() => _ = AppUpdate.CheckAtStartAsync();
}
