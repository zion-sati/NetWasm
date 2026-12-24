// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;

namespace NetWasm.Hosting.Generation;

/// <summary>Writes the file functions of a program whose files a finder finds, and leaves every other import to another writer.</summary>
public sealed class FileSystemWasiFunctionWriter : IHostWasiFunctionWriter
{
    private readonly FrozenDictionary<string, HostExpression> _functions;
    private readonly IHostFilesFinder _files;
    private readonly IHostWasiFunctionWriter _others;

    public FileSystemWasiFunctionWriter(
        FrozenDictionary<string, HostExpression> functions,
        IHostFilesFinder files,
        IHostWasiFunctionWriter others)
    {
        _functions = functions ?? throw new ArgumentNullException(nameof(functions));
        _files = files ?? throw new ArgumentNullException(nameof(files));
        _others = others ?? throw new ArgumentNullException(nameof(others));
    }

    public HostWasiFunction? Write(JavaScriptHostRequest request, WasmFunctionImport import)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(import);
        if (!import.IsFileSystem || _files.Find(request) is not { } files) return _others.Write(request, import);
        return _functions.TryGetValue($"{import.WasiInterface}#{import.Name}", out var function) ? new(function, files) : null;
    }
}
