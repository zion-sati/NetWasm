// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

// The update as the body's first statement, `i = i - c`, as upstream's searches count down what is left.
internal sealed class UpdateAtHeadReader(ICounterUpdateParser updates) : ICounterUpdateReader
{
    private readonly ICounterUpdateParser _updates = updates ?? throw new ArgumentNullException(nameof(updates));

    public (int Load, int Store, int Step)? Read(ByRefLoop loop, int counter)
    {
        var instructions = loop.Body.Instructions;
        var sequence = new InstructionSequence(instructions);
        var load = sequence.Next(loop.Head - 1, loop.Condition);
        var constant = sequence.Next(load, loop.Condition);
        var operation = sequence.Next(constant, loop.Condition);
        if (operation < loop.Condition && instructions[operation].Operation == CilOperation.ConvertNativeInt)
        {
            operation = sequence.Next(operation, loop.Condition);
        }
        var store = sequence.Next(operation, loop.Condition);
        return store < loop.Condition && _updates.Parse(loop, counter, store, CilOperation.Subtract) is { } update && update.Load == load
            ? update
            : null;
    }
}
