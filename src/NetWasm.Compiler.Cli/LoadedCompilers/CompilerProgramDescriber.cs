// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

internal sealed class CompilerProgramDescriber : ICompilerProgramDescriber
{
    public IEnumerable<string> Describe(CompilerProgram program)
    {
        ArgumentNullException.ThrowIfNull(program);
        var file = new FileInfo(program.Path);
        return
        [
            NwcBanner.InformationalVersion(),
            file.FullName,
            file.Length.ToString(CultureInfo.InvariantCulture),
            file.LastWriteTimeUtc.Ticks.ToString(CultureInfo.InvariantCulture),
            program.WorkingFolder,
            .. program.Arguments,
            // Where nwc is not one native file, they are what runs.
            .. Directory.EnumerateFiles(program.Folder, "*.dll").Order(StringComparer.Ordinal).SelectMany(static path => new[] { path, ModuleId(path) }),
        ];
    }

    // A native library has none, and its size and time are what tells it.
    private static string ModuleId(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        using var image = new PEReader(stream);
        if (!image.HasMetadata) return $"{stream.Length} {File.GetLastWriteTimeUtc(path).Ticks}";
        var metadata = image.GetMetadataReader();
        return metadata.GetGuid(metadata.GetModuleDefinition().Mvid).ToString();
    }
}
