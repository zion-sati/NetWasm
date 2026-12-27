// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using System.Text.Json;

namespace NetWasm.Compiler.Cli.Artifacts;

// A build that was stopped may have left no file, or a part of one. Either way nothing is known of the last build.
internal sealed class HotReloadBuildFileReader(ITextFileReader files) : IHotReloadBuildFileReader
{
    private readonly ITextFileReader _files = files ?? throw new ArgumentNullException(nameof(files));

    public HotReloadBuildFile? Read(string coreModulePath)
    {
        ArgumentNullException.ThrowIfNull(coreModulePath);
        try
        {
            return JsonSerializer.Deserialize(
                _files.Read(coreModulePath + HotReloadBuildFile.Suffix), CliJsonContext.Default.HotReloadBuildFile);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException or JsonException)
        {
            return null;
        }
    }
}
