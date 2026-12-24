// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.NullChecks.Receivers;

// How deep beneath the top of the stack an access's object reference lies. A
// method called directly, as a chained constructor or `this.Ensure(4)` is, takes
// its object as a receiver too, which tells the receiver prover what this it passes.
internal sealed class ReceiverDepthReader(ICalledMethodResolver calledMethods) : IReceiverDepthReader
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));

    public int Read(CilInstruction instruction) => instruction.Operation switch
    {
        CilOperation.LoadField or CilOperation.LoadFieldAddress => 1,
        CilOperation.StoreField => 2,
        CilOperation.CallVirtual when _calledMethods.Resolve(instruction) is { Definition.IsStatic: false } callee =>
            callee.ArgumentCount,
        CilOperation.Call when _calledMethods.Resolve(instruction) is { } callee && ConstructorReceivers.IsClassInstanceMethod(callee) =>
            callee.ArgumentCount,
        _ => 0,
    };
}
