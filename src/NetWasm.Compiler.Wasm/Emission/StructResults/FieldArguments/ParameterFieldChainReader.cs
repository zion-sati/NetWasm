// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;

namespace NetWasm.Compiler.Wasm.Emission.StructResults.FieldArguments;

internal sealed class ParameterFieldChainReader(IInstanceFieldPlaceReader fields) : IParameterFieldChainReader
{
    private readonly IInstanceFieldPlaceReader _fields = fields ?? throw new ArgumentNullException(nameof(fields));

    public ParameterFieldChain? Read(ImmutableArray<CilInstruction> instructions, int index, FieldArgument fieldArgument)
    {
        var at = index + 1;
        while (at < instructions.Length && instructions[at].Operation == CilOperation.Nop)
        {
            at++;
        }
        var chain = new List<int>();
        while (at + 2 < instructions.Length && instructions[at].Operation == CilOperation.Duplicate &&
            instructions[at + 1].Operation == CilOperation.LoadField &&
            instructions[at + 2].Operation == CilOperation.StoreLocal)
        {
            chain.Add(at + 1);
            at += 3;
        }
        if (at >= instructions.Length || instructions[at].Operation != CilOperation.LoadField)
        {
            return null;
        }
        chain.Add(at);
        var shape = fieldArgument.Shape;
        var loads = ImmutableArray.CreateBuilder<ParameterFieldLoad>();
        foreach (var load in chain)
        {
            if (_fields.Read(instructions[load]) is not { } place)
            {
                return null;
            }
            var lane = shape.LaneOf(place.Offset, place.Type);
            if (lane < 0)
            {
                return null;
            }
            loads.Add(new(instructions[load].Offset, fieldArgument.FirstParameter + lane, shape.Fields[lane].Kind));
        }
        return new(loads.ToImmutable(), at);
    }
}
