// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants.StructParameters;

internal sealed class ParameterFieldLoadReader : IParameterFieldLoadReader
{
    public ParameterFieldLoads Read(ImmutableArray<CilInstruction> instructions, int position)
    {
        var sequence = new InstructionSequence(instructions);
        CilOperation? At(int index) => index < instructions.Length ? instructions[index].Operation : null;

        var addresses = ImmutableArray.CreateBuilder<int>();
        var loads = ImmutableArray.CreateBuilder<int>();
        addresses.Add(position);
        var next = sequence.Next(position);
        while (At(next) == CilOperation.Duplicate)
        {
            var load = sequence.Next(next);
            var store = sequence.Next(load);
            if (At(load) != CilOperation.LoadField || At(store) != CilOperation.StoreLocal) return ParameterFieldLoads.None;
            addresses.Add(next);
            loads.Add(load);
            next = sequence.Next(store);
        }
        if (At(next) != CilOperation.LoadField) return ParameterFieldLoads.None;
        loads.Add(next);
        return new(addresses.ToImmutable(), loads.ToImmutable());
    }
}
