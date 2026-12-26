// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressLifetimes;

// A call through a pointer, a slot or a constrained type may run any method, so one of those given an address is unknown.
internal sealed class GivenCalleeReader(
    IAddressCarrierClassifier carriers,
    ICalledMethodResolver calledMethods,
    IGivenArgumentTypeReader given) : IGivenCalleeReader
{
    private readonly IAddressCarrierClassifier _carriers = carriers ?? throw new ArgumentNullException(nameof(carriers));
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly IGivenArgumentTypeReader _given = given ?? throw new ArgumentNullException(nameof(given));

    public bool TryRead(AddressedCode code, int index, out AddressedCallee? callee)
    {
        ArgumentNullException.ThrowIfNull(code);
        callee = null;
        var instruction = code.Block[index];
        if (instruction.Operation == CilOperation.CallIndirect) return false;
        if (instruction.Operation is not (CilOperation.Call or CilOperation.CallVirtual or CilOperation.NewObject)) return true;
        if (_calledMethods.Resolve(instruction) is not { } called) return false;
        var target = new AddressedCallee(called, instruction.Operation == CilOperation.NewObject);
        var stack = code.Stacks[instruction.Offset];
        var types = _given.Read(target);
        var given = false;
        for (var argument = 0; argument < types.Length; argument++)
        {
            if (_carriers.Carries(types[argument])) given = true;
            else if (stack[^(types.Length - argument)] == CliValueKind.ManagedAddress) return false;
        }
        if (!given) return true;
        if (instruction.Operation == CilOperation.CallVirtual || CilPrefixes.FirstOf(code.Block, index) != index) return false;
        callee = target;
        return true;
    }
}
