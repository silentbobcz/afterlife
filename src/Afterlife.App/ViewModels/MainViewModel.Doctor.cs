using System.IO;
using Afterlife.App.Services;
using Afterlife.Core;
using Afterlife.Infrastructure;

namespace Afterlife.App.ViewModels;

public sealed partial class MainViewModel
{
    private Task LibraryDoctorAsync() => RunUiAsync(async () =>
    {
        if (!_host.IsOpen || IsOperating) return;
        IsOperating = true;
        CanApply = false;
        CanLaunch = false;
        try
        {
            var broken = await CheckLibraryAsync();
            if (broken is null) { Say(I18n.Text("Library check cancelled."), Tone.Info); return; }
            if (broken.Count == 0) { Say(I18n.Text("Library verified. All package files match their manifests."), Tone.Ok); return; }

            var remaining = broken.ToList();
            while (remaining.Count > 0)
            {
                var report = remaining.SelectMany(item => item.Problems.Select(reason =>
                    $"{item.Package.ModName} {item.Package.Version} · {reason}")).ToList();
                var review = new ConfirmVm(I18n.Text("LIBRARY DOCTOR"),
                    I18n.Format($"Found problems in {Plural.Of(remaining.Count, "package")}. Repairs keep your profiles, settings and game files unchanged."),
                    I18n.Text("CHOOSE REPAIR"), lines: report, linesTitle: I18n.Text("FILES TO CHECK")) { CancelLabel = I18n.Text("Close") };
                if (!await AskAsync(review)) return;
                var pick = new ChoiceVm(I18n.Text("REPAIR A PACKAGE"), I18n.Text("Choose the version to restore."),
                    remaining.Select(x => $"{x.Package.ModName} {x.Package.Version} · {x.Package.PackageId}").ToList(), I18n.Text("CONTINUE"));
                var index = remaining.Count == 1 ? 0 : await AskAsync(pick, v => ((ChoiceVm)v).Result);
                if (index is null) return;
                var p = remaining[index.Value].Package;
                try
                {
                    if (!await RepairPackageAsync(p)) return;
                    remaining.RemoveAt(index.Value);
                }
                catch (Exception ex) when (IsExpected(ex))
                {
                    if (!await AskAsync(new ConfirmVm(I18n.Text("REPAIR INCOMPLETE"), ex.Message, I18n.Text("TRY AGAIN")))) return;
                }
            }
            Say(I18n.Format($"Library repaired. Verified {Plural.Of(broken.Count, "package")}."), Tone.Ok);
        }
        finally
        {
            IsOperating = false;
            await RefreshAsync(rescan: true);
        }
    });

    private async Task<IReadOnlyList<DamagedPackage>?> CheckLibraryAsync()
    {
        using var cancel = new CancellationTokenSource();
        var dialog = new ConfirmVm(I18n.Text("LIBRARY DOCTOR"), I18n.Text("Reading every package and checking its contents against the original manifest."),
            I18n.Text("HIDE"), lines: null) { CancelLabel = I18n.Text("Stop check"), InfoTitle = I18n.Text("PROGRESS"), InfoLines = [I18n.Text("Starting…")] };
        var progress = new Progress<string>(text => dialog.InfoLines = [text]);
        var scan = _host.RunAsync(c => LibraryDoctor.Scan(c, cancel.Token, progress));
        await AskAsync(dialog, async _ =>
        {
            if (await Task.WhenAny(scan, dialog.Result) == dialog.Result && !await dialog.Result) cancel.Cancel();
            return true;
        });
        try { return await scan; }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested) { return null; }
    }

    private async Task<bool> RepairPackageAsync(PackageManifest p)
    {
        var link = AppEdition.Offline ? null : LibraryDoctor.ExactDownload(p);
        var premium = _nexusAccount?.IsPremium == true;
        var options = new List<string> { I18n.Text("Choose an archive on this computer") };
        if (link is not null) options.Add(premium ? I18n.Format($"Download Nexus file #{link.FileId}") : I18n.Format($"Open Nexus file #{link.FileId} for manual download"));
        var cached = p.SourceArchiveName is { Length: > 0 } name && name == Path.GetFileName(name)
            ? Path.Combine(_host.Library!.Downloads, name) : null;
        if (File.Exists(cached)) options.Add(I18n.Text("Use the archive in library downloads"));
        var source = new ChoiceVm(I18n.Text("REPAIR FROM ARCHIVE"),
            I18n.Format($"{p.ModName} {p.Version} · {p.SourceArchiveName ?? I18n.Text("original files")}. Only an exact match can repair this package."),
            options, I18n.Text("CONTINUE"));
        var pick = await AskAsync(source, v => ((ChoiceVm)v).Result);
        if (pick is null) return false;

        string? path = null;
        if (pick == 1 && link is not null)
        {
            if (premium && NexusKeyStore.Load() is { } key)
            {
                var got = await DownloadNexusFileAsync(link, key);
                if (got is null) return false;
                path = got.Value.Dest;
            }
            else
            {
                AppLinks.Open($"{link.ModPage}?tab=files&file_id={link.FileId}");
                if (!await AskAsync(new ConfirmVm(I18n.Text("MANUAL DOWNLOAD"),
                    I18n.Format($"Use Manual Download for file #{link.FileId}. When it finishes, choose the saved archive here."), I18n.Text("CHOOSE FILE")))) return false;
            }
        }
        else if (pick > 0) path = cached;
        if (path is null)
        {
            var picker = new Microsoft.Win32.OpenFileDialog
            {
                Title = I18n.Format($"Repair {p.ModName} {p.Version}"),
                Filter = I18n.FileFilter("Mod archives|*.zip;*.7z;*.rar;*.archive;*.xl|All files|*.*")
            };
            if (picker.ShowDialog() != true) return false;
            path = picker.FileName;
        }
        var result = await _host.RunAsync(c => LibraryDoctor.Repair(c, p.PackageId, path));
        if (result.Analysis.Status == ImportStatus.NeedsChoice && result.Analysis.RootCandidates.Count > 0)
        {
            var variant = await AskAsync(new VariantChoiceVm(Path.GetFileName(path), result.Analysis.RootCandidates, result.Analysis.Warnings));
            if (variant is null) return false;
            result = await _host.RunAsync(c => LibraryDoctor.Repair(c, p.PackageId, path, variant));
        }
        if (!result.Succeeded) throw new ImportException(I18n.Text("Cannot restore this archive. ") + string.Join(" · ", result.Analysis.Problems));
        return true;
    }
}
