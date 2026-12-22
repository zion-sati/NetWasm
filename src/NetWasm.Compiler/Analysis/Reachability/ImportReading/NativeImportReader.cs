// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.NativeInterop;

namespace NetWasm.Compiler.Analysis.Reachability.ImportReading;

internal sealed class NativeImportReader(INativeDeclarationValidator nativeDeclarations, ITypeDefinitionResolver typeDefinitions)
    : INativeImportReader
{
    private readonly INativeDeclarationValidator _nativeDeclarations = nativeDeclarations ?? throw new ArgumentNullException(nameof(nativeDeclarations));
    private readonly ITypeDefinitionResolver _typeDefinitions = typeDefinitions ?? throw new ArgumentNullException(nameof(typeDefinitions));

    public ReachabilityImportAnalysis Read(ReachabilityImportRequest request)
    {
        var method = request.Method.Definition;
        _nativeDeclarations.Validate(request.Method);
        var layoutTypes = request.Method.Signature.ParameterSignatureTypes
            .Prepend(request.Method.Signature.ReturnSignatureType)
            .Where(type => type.IsValueType &&
                type.Shape is CliTypeShape.Named or CliTypeShape.GenericInstantiation)
            .Distinct()
            .ToImmutableArray();
        // The host supplies a [WasmImportLinkage] function; its throw raises JSException.
        ImmutableArray<ReachabilityExceptionRequirement> nativeExceptions = method.NativeImport!.HasWasmImportLinkage
            ? [new(ManagedExceptionKind.JSException, "System.Runtime.InteropServices.JavaScript.JSException")]
            : [];
        return new(true,
            [.. layoutTypes.Where(type => type.Shape == CliTypeShape.GenericInstantiation)],
            [],
            [.. layoutTypes.Select(type => _typeDefinitions.ResolveTypeIdentity(type).Key).Distinct()],
            [], [], nativeExceptions, null, null, [], null);
    }
}
