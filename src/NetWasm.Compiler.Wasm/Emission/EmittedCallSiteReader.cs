// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Emission;

internal interface IEmittedCallSiteReader
{
    // The call of the program as read each call of a function's body makes, in the body's order (0 for none), or none
    // when no call names one: the calls emission recorded, which must be the body's calls, each to the same function.
    ImmutableArray<long> Read(byte[] body, IReadOnlyList<EmittedCall> calls);
}

internal sealed class EmittedCallSiteReader(IWasmIndexOperandScanner scanner) : IEmittedCallSiteReader
{
    private const byte RefFunc = 0xD2;
    private readonly IWasmIndexOperandScanner _scanner = scanner ?? throw new ArgumentNullException(nameof(scanner));

    public ImmutableArray<long> Read(byte[] body, IReadOnlyList<EmittedCall> calls)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(calls);
        if (calls.All(static call => call.Site == 0)) return [];
        var callees = _scanner.Scan(body)
            .Where(operand => operand.Space == WasmIndexSpace.Function && body[operand.Offset - 1] != RefFunc)
            .Select(static operand => operand.Index)
            .ToArray();
        if (!callees.SequenceEqual(calls.Select(static call => call.Callee)))
        {
            throw new InvalidOperationException(
                $"A function's body makes {callees.Length} calls, but emission recorded {calls.Count} written as " +
                "instructions, or not in that order: a call was written as bytes, so the calls' sites cannot be placed.");
        }
        return [.. calls.Select(static call => call.Site)];
    }
}
