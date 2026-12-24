// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace NetWasm.Compiler.ComponentModel.WasmToolsCache;

// A result is kept under the command, its arguments and its input files' contents.
internal sealed class WasmToolsCacheKeyBuilder(ExternalToolCommand command, string cacheDirectory) : IWasmToolsCacheKeyBuilder
{
    private static readonly ImmutableArray<ImmutableArray<string>> PureCommands =
    [
        ["component", "wit"],
        ["component", "embed"],
        ["parse"],
    ];

    private readonly ExternalToolCommand _command = command ?? throw new ArgumentNullException(nameof(command));
    private readonly string _cacheDirectory = !string.IsNullOrWhiteSpace(cacheDirectory)
        ? cacheDirectory
        : throw new ArgumentException("The wasm-tools cache needs a directory.", nameof(cacheDirectory));

    public WasmToolsCacheKey? Build(ImmutableArray<string> arguments)
    {
        string? outputPath = null;
        if (!PureCommands.Any(pure => arguments.Length > pure.Length &&
                arguments.Take(pure.Length).SequenceEqual(pure, StringComparer.Ordinal)))
        {
            return null;
        }
        var text = new StringBuilder("netwasm-wasm-tools-cache-1\n");
        text.Append(_command.Executable).Append('\n');
        foreach (var prefix in _command.ArgumentPrefix)
        {
            text.Append(prefix).Append('\0').Append(Stamp(prefix)).Append('\n');
        }
        for (var index = 0; index < arguments.Length; index++)
        {
            var argument = arguments[index];
            if ((argument is "-o" or "--output") && index + 1 < arguments.Length)
            {
                outputPath = arguments[++index];
                text.Append("<output>\n");
            }
            else if (Directory.Exists(argument))
            {
                return null;
            }
            else if (File.Exists(argument))
            {
                text.Append("<file>\0").Append(Path.GetFileName(argument)).Append('\0')
                    .Append(Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(argument)))).Append('\n');
            }
            else
            {
                text.Append(argument).Append('\n');
            }
        }
        var key = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())));
        return new WasmToolsCacheKey(key, Path.Combine(_cacheDirectory, key[..2], key), outputPath);
    }

    // The tool's own files are identified by size and write time, as hashing the tool on
    // every call would cost what the cache saves.
    private static string Stamp(string path)
    {
        if (!File.Exists(path))
        {
            return string.Empty;
        }
        var file = new FileInfo(path);
        return $"{file.Length}:{file.LastWriteTimeUtc.Ticks}";
    }
}
