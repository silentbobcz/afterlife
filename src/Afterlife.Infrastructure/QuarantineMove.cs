using System.Runtime.InteropServices;

namespace Afterlife.Infrastructure;

/// <summary>
/// Takes a file out of the game with one atomic rename instead of copy, verify and delete. Works only inside one
/// volume; whether that is the case is not guessed from the paths but left to the system, which refuses a rename
/// across volumes. Whenever it says false the file is untouched and the caller copies it the slow, verified way.
/// </summary>
public static class SameVolumeMove
{
    /// <summary>
    /// Renames <paramref name="source"/> to <paramref name="target"/> when the file still has the size and write
    /// time it had before it was hashed. Never overwrites and never copies. False: nothing was moved.
    /// </summary>
    public static bool TryRename(string source, string target, FileMeta hashedAt)
    {
        try
        {
            // Held across the check and the rename: it lets the rename through but no writer, and it cannot be
            // opened at all while somebody else is writing, so the file cannot change after the comparison below.
            using var hold = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete, 1, FileOptions.None);
            var now = new FileInfo(source);
            if (!now.Exists || now.Length != hashedAt.Size || now.LastWriteTimeUtc.Ticks != hashedAt.MTimeTicks) return false;
            if (File.Exists(target) || Directory.Exists(target)) return false;
            if (!Rename(source, target)) return false;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException or System.Security.SecurityException)
        {
            return false;
        }
        ClearReadOnly(target);
        return true;
    }

    private static bool Rename(string source, string target)
    {
        if (OperatingSystem.IsWindows())
            // No flags: without MOVEFILE_COPY_ALLOWED another volume (also one mounted into a folder) fails instead of
            // being copied behind our back, and without MOVEFILE_REPLACE_EXISTING an occupied target fails too.
            return MoveFileEx(Extended(source), Extended(target), 0);
        // Elsewhere (the tests on Linux) the runtime's move is the closest thing; it does not replace a target either.
        File.Move(source, target, overwrite: false);
        return true;
    }

    /// <summary>A stored file must not stay read-only: the copy path never kept that attribute and emptying Removed would fail on it.</summary>
    private static void ClearReadOnly(string path)
    {
        try
        {
            var attributes = File.GetAttributes(path);
            if ((attributes & FileAttributes.ReadOnly) != 0) File.SetAttributes(path, attributes & ~FileAttributes.ReadOnly);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    /// <summary>Long paths need the extended prefix when they go to the system directly.</summary>
    private static string Extended(string path)
    {
        var full = Path.GetFullPath(path);
        if (full.Length < 248 || full.StartsWith(@"\\?\", StringComparison.Ordinal)) return full;
        return full.StartsWith(@"\\", StringComparison.Ordinal) ? @"\\?\UNC\" + full[2..] : @"\\?\" + full;
    }

    [DllImport("kernel32.dll", EntryPoint = "MoveFileExW", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool MoveFileEx(string existingFileName, string newFileName, uint flags);
}
