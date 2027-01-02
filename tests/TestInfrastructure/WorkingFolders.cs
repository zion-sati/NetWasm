// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.TestInfrastructure;

internal static class WorkingFolders
{
    // As the system names it to a process that is started there: on Windows as it is written, and elsewhere without a link in it.
    // On macOS the folder for temporary files is behind one.
    public static string NameOf(string folder)
    {
        if (OperatingSystem.IsWindows() || Path.GetDirectoryName(folder) is not { } parent) return folder;
        var path = Path.Combine(NameOf(parent), Path.GetFileName(folder));
        return Directory.ResolveLinkTarget(path, returnFinalTarget: true) is { } target ? NameOf(target.FullName) : path;
    }
}
