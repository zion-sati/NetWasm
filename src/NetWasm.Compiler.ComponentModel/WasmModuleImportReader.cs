// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ComponentModel.Merging;

namespace NetWasm.Compiler.ComponentModel;

/// <summary>An import of a core module: the module it names and the name within it.</summary>
public sealed record WasmModuleImport(string Module, string Name);

public interface IWasmModuleImportReader
{
    ImmutableArray<WasmModuleImport> Read(string modulePath);
}

/// <summary>
/// Reads a core module's imports, of every kind, from its import section, as the merger reads them; the rest of the
/// module is skipped unread.
/// </summary>
public sealed class WasmModuleImportReader(IByteFileReader files) : IWasmModuleImportReader
{
    private readonly IByteFileReader _files = files ?? throw new ArgumentNullException(nameof(files));

    public ImmutableArray<WasmModuleImport> Read(string modulePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(modulePath);
        return [.. WasmMergeModule.ParseImports(new(modulePath, _files.Read(modulePath)))
            .Select(static import => new WasmModuleImport(import.Module, import.Name))];
    }
}
