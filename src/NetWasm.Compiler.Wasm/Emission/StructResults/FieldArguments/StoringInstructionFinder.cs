// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;

namespace NetWasm.Compiler.Wasm.Emission.StructResults.FieldArguments;

internal sealed class StoringInstructionFinder(IWholeStoreTypeReader stores) : IStoringInstructionFinder
{
    private readonly IWholeStoreTypeReader _stores = stores ?? throw new ArgumentNullException(nameof(stores));

    public int? Find(FieldArgumentScan scan, ImmutableArray<CilInstruction> instructions, int index, CliTypeIdentity type)
    {
        ArgumentNullException.ThrowIfNull(scan);
        ArgumentNullException.ThrowIfNull(type);
        var next = index + 1;
        while (next < instructions.Length && instructions[next].Operation == CilOperation.Nop) next++;
        return next < instructions.Length &&
            _stores.Read(scan.Method, instructions[next], scan.OwnedStores, scan.LaneLocals)?.CanonicalName == type.CanonicalName
            ? instructions[next].Offset
            : null;
    }
}
