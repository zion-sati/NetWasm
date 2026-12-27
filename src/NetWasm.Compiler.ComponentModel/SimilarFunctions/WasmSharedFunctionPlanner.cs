// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;

namespace NetWasm.Compiler.ComponentModel.SimilarFunctions;

// Places whose values agree within every copy, such as a type's handle passed to several calls, share one parameter.
public sealed class WasmSharedFunctionPlanner : IWasmSharedFunctionPlanner
{
    public WasmSharedFunction Plan(WasmSimilarFunctions functions, int parameterCount)
    {
        ArgumentNullException.ThrowIfNull(functions);
        var copies = functions.Copies;
        var values = new WasmPlaceValue[copies[0].Places.Count];
        var constants = new List<int>();
        var callees = new List<int>();
        var found = new Dictionary<long[], WasmPlaceValue>(new ArrayContentComparer<long>());
        for (var place = 0; place < values.Length; place++)
        {
            // The place's value in each copy, after its opcode: equal bits of two types are two values.
            long[] column = [copies[0].Places[place].Opcode, .. copies.Select(copy => copy.Places[place].Value)];
            if (!column.AsSpan(1).ContainsAnyExcept(column[1])) continue;
            if (!found.TryGetValue(column, out var value))
            {
                var isCall = copies[0].Places[place].IsCall;
                var sources = isCall ? callees : constants;
                value = new(isCall ? WasmPlaceSource.Table : WasmPlaceSource.Parameter, sources.Count);
                sources.Add(place);
                found.Add(column, value);
            }
            values[place] = value;
        }
        return new(functions, parameterCount, values, constants, callees);
    }
}
