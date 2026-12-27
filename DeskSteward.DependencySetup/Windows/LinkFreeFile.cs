namespace DeskSteward.DependencySetup;

internal static class LinkFreeFile
{
    private const string DevicePrefix = @"\\?\";
    private const int LongestPath = 32_767;

    /// <summary>
    /// Opens the file for reading, or returns null when a link or junction leads somewhere else than
    /// the path says. The check uses the open handle, so the target cannot be swapped afterwards.
    /// </summary>
    public static unsafe FileStream? OpenRead(string path)
    {
        var stream = File.OpenRead(path);
        var buffer = new char[LongestPath];
        uint length;
        fixed (char* start = buffer)
        {
            length = NativeMethods.GetFinalPathNameByHandleW(stream.SafeFileHandle, start, LongestPath, 0);
        }

        var opened = length is > 0 and < LongestPath ? new string(buffer, 0, (int)length) : "";
        if (opened.StartsWith(DevicePrefix, StringComparison.Ordinal))
        {
            opened = opened[DevicePrefix.Length..];
        }

        if (string.Equals(opened, Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase))
        {
            return stream;
        }

        stream.Dispose();
        return null;
    }
}