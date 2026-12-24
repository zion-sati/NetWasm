// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;

namespace NetWasm.Compiler.Wasm.Emission.Planning;

internal sealed class InteropImportPlacer : IInteropImportPlacer
{
    public InteropImportPlan Place(InteropImportNeeds needs, int firstIndex)
    {
        ArgumentNullException.ThrowIfNull(needs);
        var imports = ImmutableArray.CreateBuilder<WasmFunctionImport>();

        var stringLength = Append(
            imports,
            needs.Strings,
            firstIndex,
            WasmRuntimeImports.CreateHostInteropStringResultImports(),
            out var copyString);
        var releaseHandle = AppendSingle(
            imports,
            needs.Strings || needs.Objects,
            firstIndex,
            WasmRuntimeImports.CreateHostInteropHandleImports());
        var releaseSubscription = AppendSingle(
            imports,
            needs.Subscriptions,
            firstIndex,
            WasmRuntimeImports.CreateHostInteropSubscriptionImports());

        return new(imports.ToImmutable(), stringLength, copyString, releaseHandle, releaseSubscription);
    }

    private static OptionalFunctionIndex Append(
        ImmutableArray<WasmFunctionImport>.Builder destination,
        bool required,
        int firstIndex,
        IReadOnlyList<WasmFunctionImport> imports,
        out OptionalFunctionIndex second)
    {
        if (!required)
        {
            second = OptionalFunctionIndex.Missing;
            return OptionalFunctionIndex.Missing;
        }

        var first = OptionalFunctionIndex.At(firstIndex + destination.Count);
        destination.AddRange(imports);
        second = OptionalFunctionIndex.At(first.Value + 1);
        return first;
    }

    private static OptionalFunctionIndex AppendSingle(
        ImmutableArray<WasmFunctionImport>.Builder destination,
        bool required,
        int firstIndex,
        IReadOnlyList<WasmFunctionImport> imports)
    {
        if (!required)
        {
            return OptionalFunctionIndex.Missing;
        }

        var index = OptionalFunctionIndex.At(firstIndex + destination.Count);
        destination.AddRange(imports);
        return index;
    }
}
