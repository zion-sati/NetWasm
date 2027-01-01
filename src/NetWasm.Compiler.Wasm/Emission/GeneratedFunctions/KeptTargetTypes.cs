// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;

/// <summary>The types of the functions a delegate may call that no binding names (IKeptDelegateTargetTypeReader), each with its index among the module's types.</summary>
internal sealed record KeptTargetTypes(ImmutableArray<NumberedFunctionType> Types)
{
    public static KeptTargetTypes None { get; } = new([]);

    // The module's first types, in this order.
    public static KeptTargetTypes First(ImmutableArray<WasmFunctionType> types) => new([.. types.Select(static (type, index) => new NumberedFunctionType(type, index))]);

    public int IndexOf(WasmFunctionType type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return Types.First(candidate => candidate.Type.SameAs(type)).Index;
    }
}

internal sealed record NumberedFunctionType(WasmFunctionType Type, int Index);
