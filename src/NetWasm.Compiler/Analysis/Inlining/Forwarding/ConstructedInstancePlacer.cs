// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Inlining.Expansion;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining.Forwarding;

internal sealed class ConstructedInstancePlacer(IConstructionDestinationFinder destinations) : IConstructedInstancePlacer
{
    private readonly IConstructionDestinationFinder _destinations = destinations ?? throw new ArgumentNullException(nameof(destinations));

    public ConstructedInstance Place(StackSlotProducers producers, int construction, CliTypeIdentity type, InliningOutput output)
    {
        ArgumentNullException.ThrowIfNull(producers);
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(output);
        if (_destinations.Find(producers, construction, type) is { } store)
        {
            return new(((CilOperand.Index)producers.Body.Instructions[store].Operand).Value, store);
        }
        var local = output.Locals.Count;
        output.Locals.Add(type.StackKind);
        output.LocalTypes.Add(type);
        return new(local, null);
    }
}
