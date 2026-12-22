// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.WasmToolsCache;

namespace NetWasm.Compiler.ComponentModel.Tests.WasmToolsCache;

// A test with a directory of its own to keep inputs and cache entries in.
public abstract class CacheDirectoryTests : IDisposable
{
    protected string Root { get; } = Directory.CreateTempSubdirectory("netwasm-wasm-tools-cache-").FullName;

    protected string CacheDirectory => Path.Combine(Root, "cache");

    public void Dispose()
    {
        Directory.Delete(Root, recursive: true);
        GC.SuppressFinalize(this);
    }

    protected string Input(string name, string content)
    {
        var path = Path.Combine(Root, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
        return path;
    }
}
