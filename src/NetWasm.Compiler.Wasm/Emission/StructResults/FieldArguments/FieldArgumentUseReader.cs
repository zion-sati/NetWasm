// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;

namespace NetWasm.Compiler.Wasm.Emission.StructResults.FieldArguments;

// The whole load of an argument is forwarded to a call, returned or stored into a frame local; its address goes to field
// loads. The first of these the use fits is its use; any other (an argument store, a whole load that goes elsewhere) needs
// the argument in the frame.
internal sealed class FieldArgumentUseReader(
    IForwardedCallFinder forwards,
    IReturnedArgumentFinder returns,
    IStoringLocalFinder stores,
    IParameterFieldChainReader chains) : IFieldArgumentUseReader
{
    private readonly IForwardedCallFinder _forwards = forwards ?? throw new ArgumentNullException(nameof(forwards));
    private readonly IReturnedArgumentFinder _returns = returns ?? throw new ArgumentNullException(nameof(returns));
    private readonly IStoringLocalFinder _stores = stores ?? throw new ArgumentNullException(nameof(stores));
    private readonly IParameterFieldChainReader _chains = chains ?? throw new ArgumentNullException(nameof(chains));

    public FieldArgumentUses? Read(FieldArgumentScan scan, StructuredBlockDefinition block, int index, FieldArgument fieldArgument)
    {
        ArgumentNullException.ThrowIfNull(scan);
        ArgumentNullException.ThrowIfNull(block);
        ArgumentNullException.ThrowIfNull(fieldArgument);
        var instructions = block.Instructions;
        var instruction = instructions[index];
        if (instruction.Operation == CilOperation.LoadArgumentAddress)
        {
            return _chains.Read(instructions, index, fieldArgument) is { } chain
                ? new([], [], [], [new FieldReadUse(instruction.Offset, chain.Loads, chain.Last)])
                : null;
        }
        if (instruction.Operation != CilOperation.LoadArgument)
        {
            return null;
        }
        if (_forwards.Find(instructions, index) is { } call)
        {
            return new([new ForwardedUse(instruction.Offset, call)], [], [], []);
        }
        if (_returns.Find(block, index, scan.ReturnShape, fieldArgument) is { } exit)
        {
            return new([], [new ReturnedUse(instruction.Offset, exit)], [], []);
        }
        // Stored whole into a value local of its type that lives in the frame: the stloc writes the parameters into the
        // local's fields, so no copy of the argument is read back. Without filters, so the local is no filter's capture.
        return !scan.HasFilters &&
            _stores.Find(scan.Method, instructions, index, fieldArgument.Shape.Type, scan.LaneLocals) is { } store
            ? new([], [], [new StoredUse(instruction.Offset, store)], [])
            : null;
    }
}
