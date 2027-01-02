// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ReturnedArguments;

// An address waits on the stack from its load to its use, so what runs in between is what starts with the address on its stack:
// in M(ref x, x++), the store to x. Whatever takes the variable's address again may write through it.
internal sealed class OverwrittenVariableAddressFinder(ISlotAccessReader accesses) : IOverwrittenVariableAddressFinder
{
    private readonly ISlotAccessReader _accesses = accesses ?? throw new ArgumentNullException(nameof(accesses));

    public ImmutableHashSet<int> Find(AddressedBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Body.Instructions;
        var found = ImmutableHashSet.CreateBuilder<int>();
        for (var index = 0; index < instructions.Length; index++)
        {
            if (_accesses.Read(instructions[index]) is not { Kind: SlotAccessKind.Store or SlotAccessKind.Address, Slot: var written }) continue;
            foreach (var producer in body.Origins.Producers[index])
            {
                if (producer >= 0 && VariableAddress.Of(instructions[producer]) == written) found.Add(producer);
            }
        }
        return found.ToImmutable();
    }
}
