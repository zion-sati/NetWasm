// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.IO;
using NetWasm.FastEdits.Compilation;

namespace NetWasm.FastEdits.HandOvers;

internal sealed class AssemblyFolderWriter : IAssemblyFolderWriter
{
    public void Write(string folder, string assemblyName, EmittedAssembly assembly)
    {
        ArgumentException.ThrowIfNullOrEmpty(folder);
        ArgumentException.ThrowIfNullOrEmpty(assemblyName);
        ArgumentNullException.ThrowIfNull(assembly);
        if (!OperatingSystem.IsWindows()) Directory.CreateDirectory(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        // Windows has no such mode. Elsewhere the folder is there by now.
        Directory.CreateDirectory(folder);
        Write(Path.Combine(folder, assemblyName + ".dll"), assembly.Assembly);
        Write(Path.Combine(folder, assemblyName + ".pdb"), assembly.Symbols);
    }

    private static void Write(string path, ImmutableArray<byte> content)
    {
        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.None };
        if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        using var file = new FileStream(path, options);
        file.Write(content.AsSpan());
    }
}
