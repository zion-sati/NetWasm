// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Loops.FieldLocals;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

// lock's Monitor.Enter(gate, ref taken) does, or TryGetValue(key, out value). From an address it keeps, a method can reach
// what lies next to the value, and what a virtual call runs is not known.
internal sealed class BorrowingCallClassifier(
    ICalledMethodResolver calledMethods,
    ICalleeKeptAddressReader keptAddresses) : IBorrowingCallClassifier
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly ICalleeKeptAddressReader _keptAddresses = keptAddresses ?? throw new ArgumentNullException(nameof(keptAddresses));

    public bool Borrows(CilInstruction call, int argument)
    {
        ArgumentNullException.ThrowIfNull(call);
        return _calledMethods.Resolve(call) is { } called &&
            (call.Operation == CilOperation.Call || !called.Definition.IsVirtual) &&
            !_keptAddresses.Keeps(called, argument);
    }
}
