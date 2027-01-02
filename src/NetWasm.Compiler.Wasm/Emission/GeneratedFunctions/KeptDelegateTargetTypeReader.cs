// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.StructResults;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;

// Only a program that takes edits has any (KeptDelegateTargetEmitter): for each Invoke, a function that takes the delegate's target
// in the delegate's place, and one that takes none.
internal sealed class KeptDelegateTargetTypeReader(IManagedMethodFunctionTypeResolver functionTypes, IStructResultClassifier structResults)
    : IKeptDelegateTargetTypeReader
{
    private readonly IManagedMethodFunctionTypeResolver _functionTypes = functionTypes ?? throw new ArgumentNullException(nameof(functionTypes));
    private readonly IStructResultClassifier _structResults = structResults ?? throw new ArgumentNullException(nameof(structResults));

    public ImmutableArray<WasmFunctionType> Read(ImmutableArray<MethodInstanceModel> invokes, PatchReserve reserve)
    {
        if (reserve == PatchReserve.None) return [];
        var types = ImmutableArray.CreateBuilder<WasmFunctionType>();
        foreach (var invoke in invokes)
        {
            var type = _functionTypes.Resolve(invoke);
            Add(type);
            Add(DelegateInvokeSignature.Of(invoke, _structResults).WithoutDelegate(type));
        }
        return types.ToImmutable();

        void Add(WasmFunctionType type)
        {
            if (!types.Any(type.SameAs)) types.Add(type);
        }
    }
}
