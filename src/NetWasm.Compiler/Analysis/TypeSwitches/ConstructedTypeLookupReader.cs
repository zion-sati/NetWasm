// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.TypeSwitches;

internal interface IConstructedTypeLookupReader
{
    // The generic definition the call of Type.FindConstructedType at the index looks an instantiation of up; null where the
    // body does not name it, and the lookup can then find any type.
    CliTypeIdentity? Read(CilMethodBody body, int call);
}

// The definition is the call's last argument, so the body names it where `ldtoken G<>; MaterializeType` comes right before the
// call and control reaches both only in order. A definition from a parameter, a local, a field or a join is not named.
internal sealed class ConstructedTypeLookupReader(INonFallthroughEntryFinder nonFallthroughEntries) : IConstructedTypeLookupReader
{
    private readonly INonFallthroughEntryFinder _nonFallthroughEntries =
        nonFallthroughEntries ?? throw new ArgumentNullException(nameof(nonFallthroughEntries));

    public CliTypeIdentity? Read(CilMethodBody body, int call)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Instructions;
        if (instructions[call].Operation != CilOperation.Call) return null;
        var materialize = Before(instructions, call);
        var token = Before(instructions, materialize);
        if (token < 0 || instructions[materialize].Operation != CilOperation.MaterializeType ||
            instructions[token] is not
            { Operation: CilOperation.LoadTypeToken, Operand: CilOperand.TypeIdentity { Value: var definition } } ||
            definition.Shape != CliTypeShape.Named)
        {
            return null;
        }
        var entries = _nonFallthroughEntries.Find(body);
        for (var index = token + 1; index <= call; index++)
        {
            if (entries.Contains(instructions[index].Offset)) return null;
        }
        return definition;
    }

    // The instruction that does something before the one at the index; negative where there is none.
    private static int Before(ImmutableArray<CilInstruction> instructions, int index)
    {
        do index--;
        while (index >= 0 && instructions[index].Operation == CilOperation.Nop);
        return index;
    }
}
