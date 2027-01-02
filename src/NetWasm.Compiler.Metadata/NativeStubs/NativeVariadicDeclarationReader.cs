// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.NativeInterop;

namespace NetWasm.Compiler.Metadata.NativeStubs;

// The P/Invokes of one assembly, each read once, and those that call a C variadic function through fixed-signature
// overloads, as SQLitePCLRaw declares sqlite3_config and sqlite3_db_config: the bound declarations of one library's
// entry point, by the native signatures their stubs would call, when the planner finds the function variadic.
// Assemblies without such overloads ask the planner nothing.
internal sealed class NativeVariadicDeclarationReader : INativeVariadicDeclarationReader
{
    private readonly INativeImportDeclarationReader _nativeImports;
    private readonly INativeImportBinder _binder;
    private readonly INativeVariadicCallPlanner _planner;
    private readonly INativeMarshallingStubPlanner _stubs;

    public NativeVariadicDeclarationReader(
        INativeImportDeclarationReader nativeImports,
        INativeImportBinder binder,
        INativeVariadicCallPlanner planner,
        INativeMarshallingStubPlanner stubs)
    {
        _nativeImports = nativeImports ?? throw new ArgumentNullException(nameof(nativeImports));
        _binder = binder ?? throw new ArgumentNullException(nameof(binder));
        _planner = planner ?? throw new ArgumentNullException(nameof(planner));
        _stubs = stubs ?? throw new ArgumentNullException(nameof(stubs));
    }

    public NativeImportDeclarations Read(MetadataReader reader, DefinitionTokens tokens, SignatureTypeProvider signatures)
    {
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(tokens);
        ArgumentNullException.ThrowIfNull(signatures);
        var read = new Dictionary<int, NativeImportDeclaration>();
        var declarations = new List<(int Token, NativeImportDeclaration Import, MethodSignatureModel Native)>();
        foreach (var handle in reader.MethodDefinitions)
        {
            var method = reader.GetMethodDefinition(handle);
            if (_nativeImports.Read(reader, method) is not { } import) continue;
            read[tokens.Of(handle)] = import;
            if (import is not { IsVarArg: false, HasWasmImportLinkage: false } || !_binder.Binds(import))
                continue;
            var signature = method.DecodeSignature(signatures, genericContext: null);
            var model = new MethodSignatureModel(signature.ReturnType, signature.ParameterTypes);
            declarations.Add((tokens.Of(handle), import, _stubs.Plan(model, import: null, structs: null) ?? model));
        }
        var calls = new Dictionary<int, NativeVariadicCall>();
        foreach (var group in declarations.GroupBy(declaration => (declaration.Import.LibraryName, declaration.Import.EntryPoint)))
        {
            if (group.Count() < 2 || _planner.FixedParameters(group.Key.LibraryName, group.Key.EntryPoint,
                    [.. group.Select(declaration => declaration.Native)]) is not { } fixedParameters)
                continue;
            foreach (var declaration in group) calls[declaration.Token] = new(fixedParameters);
        }
        return new(read, calls);
    }
}
