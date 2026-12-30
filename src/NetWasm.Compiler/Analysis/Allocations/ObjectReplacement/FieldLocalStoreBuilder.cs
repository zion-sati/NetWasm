// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

// A store to a narrow field truncates, and its local keeps what it is given, so the value is converted first. A native
// integer's store takes an int as well.
internal sealed class FieldLocalStoreBuilder(ITypeDefinitionResolver typeDefinitions) : IFieldLocalStoreBuilder
{
    private readonly ITypeDefinitionResolver _typeDefinitions = typeDefinitions ??
        throw new ArgumentNullException(nameof(typeDefinitions));

    public ImmutableArray<(CilOperation Operation, CilOperand Operand)> Build(FieldLocal local)
    {
        var store = (CilOperation.StoreLocal, (CilOperand)new CilOperand.Index(local.Index));
        if (local.Type.StackKind == CliValueKind.NativeInt) return [(CilOperation.ConvertNativeInt, new CilOperand.None()), store];
        return NarrowIntegerType.Of(local.Type, _typeDefinitions) is { } narrow
            ? [(CilOperation.ConvertNumeric, narrow.Conversion), store]
            : [store];
    }
}
