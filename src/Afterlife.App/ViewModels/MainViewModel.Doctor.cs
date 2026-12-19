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
            if (broken is null) { Say("Library check cancelled.", Tone.Info); return; }
            if (broken.Count == 0) { Say("Library verified. All package files match their manifests.", Tone.Ok); return; }

            var remaining = broken.ToList();
            while (remaining.Count > 0)
            {
                var report = remaining.SelectMany(item => item.Problems.Select(reason =>
                    $"{item.Package.ModName} {item.Package.Version} · {reason}")).ToList();
                var review = new ConfirmVm("LIBRARY DOCTOR",
                    $"Found problems in {Plural.Of(remaining.Count, "package")}. Repairs keep your profiles, settings and game files unchanged.",
                    "CHOOSE REPAIR", lines: report, linesTitle: "FILES TO CHECK") { CancelLabel = "Close" };
                if (!await AskAsync(review)) return;
                var pick = new ChoiceVm("REPAIR A PACKAGE", "Choose the version to restore.",
                    remaining.Select(x => $"{x.Package.ModName} {x.Package.Version} · {x.Package.PackageId}").ToList(), "CONTINUE");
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
                    if (!await AskAsync(new ConfirmVm("REPAIR INCOMPLETE", ex.Message, "TRY AGAIN"))) return;
                }
            }
            Say($"Library repaired. Verified {Plural.Of(broken.Count, "package")}.", Tone.Ok);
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
        var dialog = new ConfirmVm("LIBRARY DOCTOR", "Reading every package and checking its contents against the original manifest.",
            "HIDE", lines: null) { CancelLabel = "Stop check", InfoTitle = "PROGRESS", InfoLines = ["Starting…"] };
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
        var options = new List<string> { "Choose an archive on this computer" };
        if (link is not null) options.Add(premium ? $"Download Nexus file #{link.FileId}" : $"Open Nexus file #{link.FileId} for manual download");
        var cached = p.SourceArchiveName is { Length: > 0 } name && name == Path.GetFileName(name)
            ? Path.Combine(_host.Library!.Downloads, name) : null;
        if (File.Exists(cached)) options.Add("Use the archive in library downloads");
        var source = new ChoiceVm("REPAIR FROM ARCHIVE",
            $"{p.ModName} {p.Version} · {p.SourceArchiveName ?? "original files"}. Only an exact match can repair this package.",
            options, "CONTINUE");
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
                if (!await AskAsync(new ConfirmVm("MANUAL DOWNLOAD",
                    $"Use Manual Download for file #{link.FileId}. When it finishes, choose the saved archive here.", "CHOOSE FILE"))) return false;
            }
        }
        else if (pick > 0) path = cached;
        if (path is null)
        {
            var picker = new Microsoft.Win32.OpenFileDialog
            {
                Title = $"Repair {p.ModName} {p.Version}",
                Filter = "Mod archives|*.zip;*.7z;*.rar;*.archive;*.xl|All files|*.*"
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
        if (!result.Succeeded) throw new ImportException("Cannot restore this archive. " + string.Join(" · ", result.Analysis.Problems));
        return true;
    }
}
