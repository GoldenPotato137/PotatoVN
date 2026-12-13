using System.Runtime.InteropServices;
using System.Text;
using GalgameManager.Models.Sources;

namespace GalgameManager.Helpers;

internal static class LibraryVolume
{
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern bool GetVolumeNameForVolumeMountPoint(string root, StringBuilder name, uint size);

    public static string? GetId(string path)
    {
        if (Path.GetPathRoot(path) is not { Length: 3 } root || root[1] != ':') return null;
        StringBuilder name = new(64);
        return GetVolumeNameForVolumeMountPoint(root, name, (uint)name.Capacity) ? name.ToString() : null;
    }

    public static bool Matches(GalgameSourceBase source) =>
        source.VolumeId is null || string.Equals(source.VolumeId, GetId(source.Path), StringComparison.OrdinalIgnoreCase);

    // Only follow a known volume, never a similarly named folder on another disk.
    public static string? FindMount(GalgameSourceBase source)
    {
        if (source.VolumeId is null || source.IsRunning || Path.GetPathRoot(source.Path) is not { Length: 3 })
            return null;
        foreach (string root in Directory.GetLogicalDrives())
        {
            if (!string.Equals(source.VolumeId, GetId(root), StringComparison.OrdinalIgnoreCase)) continue;
            string path = root + source.Path[3..];
            if (Directory.Exists(path)) return path;
        }
        return null;
    }

    public static bool IsOffline(GalgameSourceBase source)
    {
        if (source is not (ILocalGalgameSource or GalgameZipSource)) return false;
        string? root = Path.GetPathRoot(source.Path);
        return !string.IsNullOrEmpty(root) && (!Directory.Exists(root) || !Matches(source));
    }
}
