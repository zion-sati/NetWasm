// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Allocations;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

// An object of a class, or a struct in a box: the enumerator of a List read as an IEnumerable<T>.
internal sealed class ReplaceableObjectTypeReader(IReplaceableConstructionReader constructions, IBoxedStructReader boxes) : IReplaceableObjectTypeReader
{
    private readonly IReplaceableConstructionReader _constructions = constructions ?? throw new ArgumentNullException(nameof(constructions));
    private readonly IBoxedStructReader _boxes = boxes ?? throw new ArgumentNullException(nameof(boxes));

    public CliTypeIdentity? Read(CilInstruction instruction)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        return _constructions.Read(instruction)?.Type ?? _boxes.Read(instruction);
    }
}
