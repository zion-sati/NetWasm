// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.IO;

namespace NetWasm.Compiler.ComponentModel.Raw;

/// <summary>
/// Reads a core module's function imports from its type and import sections, which
/// precede its code, instead of decoding the whole module in a Node process. It
/// applies the inspection command's rules: every import is a function whose
/// signature uses i32, i64, f32 and f64 only, and repeated imports agree. A module
/// with type forms this reader does not model goes to the fallback reader. Module
/// validation belongs to linking, which validates the linked module.
/// </summary>
public sealed class WasmBinaryImportSignatureReader(
    IWasmFunctionImportReader imports,
    IRawModuleImportSignatureReader fallback) : IRawModuleImportSignatureReader
{
    private readonly IWasmFunctionImportReader _imports = imports ??
        throw new ArgumentNullException(nameof(imports));
    private readonly IRawModuleImportSignatureReader _fallback = fallback ??
        throw new ArgumentNullException(nameof(fallback));

    public ImmutableArray<RawCoreFunctionImportSignature> Read(RawModuleInspectionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        byte[] bytes;
        try
        {
            bytes = File.ReadAllBytes(request.ModulePath);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw ComponentException.Tool("raw module inspection failed with 'invalid-bytes'");
        }
        return _imports.Read(bytes) ?? _fallback.Read(request);
    }
}
