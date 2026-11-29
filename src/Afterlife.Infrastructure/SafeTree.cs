namespace Afterlife.Infrastructure;

/// <summary>
/// Measuring and deleting a folder of the library without ever entering a junction or symbolic link: whatever a link
/// points to is outside the library and is neither counted nor touched. Deleting removes the link itself.
/// </summary>
public static class SafeTree
{
    /// <summary>Junctions, symbolic links and every other reparse point; read from the entry itself, never its target.</summary>
    public static bool IsLink(FileSystemInfo entry) => (entry.Attributes & FileAttributes.ReparsePoint) != 0;

    /// <summary>
    /// Bytes of the files under a folder. The folder itself may be a link (a library kept on another disk on purpose);
    /// links found inside are skipped. What cannot be read counts as nothing.
    /// </summary>
    public static long Size(string dir)
    {
        long total = 0;
        var pending = new Stack<DirectoryInfo>();
        pending.Push(new DirectoryInfo(dir));
        while (pending.Count > 0)
        {
            try
            {
                foreach (var entry in pending.Pop().EnumerateFileSystemInfos())
                {
                    if (IsLink(entry)) continue;
                    if (entry is DirectoryInfo sub) pending.Push(sub);
                    else if (entry is FileInfo file) total += file.Length;
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        return total;
    }

    /// <summary>
    /// Deletes a folder with everything in it, read-only files included. A link is removed as a link. Throws on the
    /// first entry that cannot go; what was deleted before stays deleted.
    /// </summary>
    public static void Delete(string dir)
    {
        var top = new DirectoryInfo(dir);
        if (top.Exists) DeleteFolder(top);
    }

    private static void DeleteFolder(DirectoryInfo dir)
    {
        if (!IsLink(dir))
        {
            foreach (var entry in dir.EnumerateFileSystemInfos())
            {
                if (entry is DirectoryInfo sub) DeleteFolder(sub);
                else
                {
                    Unprotect(entry);
                    entry.Delete();
                }
            }
        }
        Unprotect(dir);
        dir.Delete(); // not recursive: a link goes alone, a real folder is empty by now
    }

    // Imported files are read-only. Windows clears the attribute on the entry itself; elsewhere a change would land
    // on a link's target, so a link is left as it is there.
    private static void Unprotect(FileSystemInfo entry)
    {
        if (IsLink(entry) && !OperatingSystem.IsWindows()) return;
        if ((entry.Attributes & FileAttributes.ReadOnly) != 0) entry.Attributes &= ~FileAttributes.ReadOnly;
    }
}
