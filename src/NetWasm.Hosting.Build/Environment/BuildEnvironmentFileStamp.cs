// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Build.Environment;

/// <summary>A file's size and last write time, or null when it does not exist. A link's are those of the file it leads to.</summary>
public static class BuildEnvironmentFileStamp
{
    public static string? Of(string path) => Target(path) is { Exists: true } file ? Of(file) : null;

    public static string Of(FileInfo file) =>
        $"{file.Length}:{file.LastWriteTimeUtc.Ticks}";

    // A link keeps its own size and time when it leads to another file, such as a tool's next version.
    private static FileInfo? Target(string path)
    {
        if (!File.Exists(path)) return null;
        var file = new FileInfo(path);
        return file.ResolveLinkTarget(returnFinalTarget: true) as FileInfo ?? file;
    }
}
