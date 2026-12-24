using System.Security.Cryptography;
using System.Text.Json;

namespace Afterlife.Infrastructure;

public sealed partial class FixerService
{
    // The fingerprint covers the complete request including the manifest id. A rejected file may have no id.
    private sealed record Receipt(string Fingerprint, FixerResult Result);
    private const string PendingKey = "fixer.pending";
    private static string FileKey(string file) => "fixer.receipt:" + file.ToUpperInvariant();
    private Receipt? Latest(string file) => Store.GetMeta(FileKey(file)) is { } json ? Json.Deserialize<Receipt>(json) : null;
    private HashSet<string> Pending() => new(Json.Deserialize<string[]>(Store.GetMeta(PendingKey) ?? "[]"), StringComparer.OrdinalIgnoreCase);

    private void ProcessFile(FileInfo file, List<FixerResult> results)
    {
        try
        {
            var target = Path.Combine(Paths.Done, file.Name);
            if (File.Exists(target)) target += "." + Guid.NewGuid().ToString("N");
            // Keep the bytes stable through import, commit and publication. Release before moving on Windows.
            using (var stream = File.OpenRead(file.FullName))
            {
                var hash = Convert.ToHexStringLower(SHA256.HashData(stream));
                var seen = $"fixer.seen:{file.Name}:{hash}";
                var receipt = Latest(file.Name);
                if (receipt?.Fingerprint != hash || receipt.Result.File != file.Name)
                {
                    if (Store.GetMeta(seen) is null)
                    {
                        var result = ExecuteOnce(file, hash, seen);
                        results.Add(result);
                        ActivityLog.Write("fixer", $"{file.Name} → {result.Status}: {result.Message}");
                        receipt = new Receipt(hash, result);
                    }
                    else receipt = null; // superseded replay: never overwrite the new owner's reply
                }
                if (receipt is not null && (Pending().Contains(file.Name) || !File.Exists(ReplyPath(file.Name))))
                {
                    if (!Deliver(receipt.Result)) return;
                }
                Directory.CreateDirectory(Paths.Done);
            }
            File.Move(file.FullName, target);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ActivityLog.Write("fixer", $"keeping {file.Name} in the inbox: {ex.Message}");
        }
    }

    private FixerResult ExecuteOnce(FileInfo file, string hash, string seen)
    {
        FixerResult result = null!;
        void Record()
        {
            Store.SetMeta(seen, result.Id ?? "");
            Queue(new Receipt(hash, result));
        }
        try
        {
            Store.InTransaction(() =>
            {
                result = IsPackage(file.Name) ? TakePackage(file) : TakeRemoval(file);
                Record();
            });
        }
        catch (Exception ex) when (ex is ImportException or JsonException or InvalidOperationException)
        {
            result = Result(file.Name, null, FixerResult.Rejected, null, ex.Message);
            Store.InTransaction(Record);
        }
        return result;
    }

    private void Queue(Receipt receipt)
    {
        var r = receipt.Result;
        Store.SetMeta(FileKey(r.File), Json.Serialize(receipt));
        if (r.Id is not null && r.Status != FixerResult.Rejected) Store.SetMeta(LastKey + r.Id, Json.Serialize(r));
        var pending = Pending();
        pending.Add(r.File);
        Store.SetMeta(PendingKey, Json.Serialize(pending));
    }

    private void UpdateReply(FixerResult result)
    {
        // An older library can still have an imported result without a request fingerprint.
        var receipt = new Receipt(Latest(result.File)?.Fingerprint ?? "", result);
        SignalRetry();
        Store.InTransaction(() => Queue(receipt));
        Deliver(result);
    }

    private string ReplyPath(string file) => Path.Combine(Paths.Outbox, file + ".result.json");

    private bool Deliver(FixerResult result)
    {
        try
        {
            Directory.CreateDirectory(Paths.Outbox);
            var path = ReplyPath(result.File);
            var json = Json.Serialize(result);
            // A crash between rename and acknowledgement leaves a complete reply in place.
            if (!File.Exists(path) || File.ReadAllText(path) != json) WriteJson(path, result);
            var pending = Pending();
            if (pending.Remove(result.File)) Store.SetMeta(PendingKey, Json.Serialize(pending));
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ActivityLog.Write("fixer", $"result for {result.File} could not be written: {ex.Message}");
            return false;
        }
    }

    private void RetryReplies()
    {
        foreach (var file in Pending())
        {
            // The inbox path first has to be matched against the stored fingerprint.
            if (!File.Exists(Path.Combine(Paths.Inbox, file)) && Latest(file) is { } receipt) Deliver(receipt.Result);
        }
    }

    // Only a wake-up hint for the three-second poll. SQLite owns the queue across restarts.
    private void SignalRetry()
    {
        try
        {
            if (!File.Exists(Paths.Retry)) File.WriteAllText(Paths.Retry, "");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ActivityLog.Write("fixer", $"could not signal pending delivery: {ex.Message}");
        }
    }

    private void FinishDelivery()
    {
        var pending = Pending();
        try
        {
            if (pending.Count > 0) SignalRetry();
            else File.Delete(Paths.Retry);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ActivityLog.Write("fixer", $"could not update delivery hint: {ex.Message}");
        }
        Prune(Paths.Done, pending);
        Prune(Paths.Outbox, pending);
    }

    private void Prune(string dir, HashSet<string> pending)
    {
        try
        {
            if (!Directory.Exists(dir)) return;
            const string suffix = ".result.json";
            var outbox = dir == Paths.Outbox;
            var files = new DirectoryInfo(dir).GetFiles(outbox ? "*" + suffix : "*");
            foreach (var f in files.OrderByDescending(f => f.LastWriteTimeUtc).Skip(KeptFiles))
            {
                var name = outbox ? f.Name[..^suffix.Length] : f.Name;
                if (!outbox && Guid.TryParseExact(Path.GetExtension(name).TrimStart('.'), "N", out _))
                    name = Path.GetFileNameWithoutExtension(name); // collision copy of a reused request name
                if (!pending.Contains(name) && !File.Exists(Path.Combine(Paths.Inbox, name))) f.Delete();
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}
