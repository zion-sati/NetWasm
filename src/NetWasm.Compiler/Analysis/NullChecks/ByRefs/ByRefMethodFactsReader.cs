// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.NullChecks.ByRefs;

internal sealed class ByRefMethodFactsReader(
    IAddressOffsetRangeFinder offsets, IElementAddressBoundsFinder bounds) : IByRefMethodFactsReader
{
    private readonly IAddressOffsetRangeFinder _offsets = offsets ?? throw new ArgumentNullException(nameof(offsets));
    private readonly IElementAddressBoundsFinder _bounds = bounds ?? throw new ArgumentNullException(nameof(bounds));

    public ByRefMethodFacts Read(ValidatedControlFlowGraph controlFlow, IReadOnlyList<BasicBlock> planned)
    {
        ArgumentNullException.ThrowIfNull(controlFlow);
        ArgumentNullException.ThrowIfNull(planned);
        var exposed = new HashSet<Slot>();
        var stores = new Dictionary<Slot, int>();
        foreach (var instruction in planned.SelectMany(static block => block.Instructions))
        {
            if (instruction.Operand is not CilOperand.Index { Value: var index }) continue;
            switch (instruction.Operation)
            {
                case CilOperation.LoadLocalAddress or CilOperation.LoadArgumentAddress:
                    exposed.Add(new(instruction.Operation == CilOperation.LoadArgumentAddress, index));
                    break;
                case CilOperation.StoreLocal or CilOperation.StoreArgument:
                    var slot = new Slot(instruction.Operation == CilOperation.StoreArgument, index);
                    stores[slot] = stores.GetValueOrDefault(slot) + 1;
                    break;
            }
        }
        return new(exposed, stores, _offsets.Find(controlFlow), _bounds.Find(controlFlow),
            controlFlow.Graph.MethodBody.NonNullArguments);
    }
}
