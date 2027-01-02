using System.IO;
using Afterlife.Core;
using Afterlife.Infrastructure;

namespace Afterlife.App.ViewModels;

public sealed partial class MainViewModel
{
    private readonly Dictionary<(string Slug, string Item), (string Path, long Size, DateTime Write)> _retryFiles = [];
    private bool _importingCollectionItem;

    private string? RetryFile(string slug, CollectionItem item)
    {
        if (!_retryFiles.Remove((slug, item.Key), out var saved)) return null;
        var file = new FileInfo(saved.Path);
        return file.Exists && file.Length == saved.Size && file.LastWriteTimeUtc == saved.Write ? file.FullName : null;
    }

    private void StopFailedImport(CollectionProgressVm progress, CollectionItem item)
    {
        if (progress.Item(item.Key) is { } row) { row.Status = I18n.Text("not imported"); row.Tone = Tone.Block; }
        progress.Failed++;
        progress.IsRunning = false;
        progress.Current = null;
        progress.StatusText = I18n.Format($"{item.Name}: import failed or was cancelled. Resume retries the saved archive if available.");
        Say(progress.StatusText, Tone.Warn);
    }

    private async Task<bool> ImportCollectionItemAsync(string slug, CollectionItem item, string file)
    {
        _importingCollectionItem = true; // Refresh runs before Attach records the newly staged package.
        try
        {
            var info = new FileInfo(file);
            if (info.Exists) _retryFiles[(slug, item.Key)] = (file, info.Length, info.LastWriteTimeUtc);
            var previous = await _host.RunAsync(c => CollectionRevision.ReplacedModId(c.Store, slug, item.Key));
            var source = item.Source == CollectionSource.Nexus
                ? new NexusSource(item.ModId!, item.FileId!, item.Name, item.Version, previous) : null;
            var imported = await ImportFilesCoreAsync([file], source, item.Choices, enable: false, quiet: true);
            if (imported.Count != 1) return false;
            await AttachAsync(slug, item, imported[0], file);
            _retryFiles.Remove((slug, item.Key));
            return true;
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            Say($"{item.Name}: {ex.Message}", Tone.Warn);
            return false;
        }
        finally { _importingCollectionItem = false; }
    }
}
