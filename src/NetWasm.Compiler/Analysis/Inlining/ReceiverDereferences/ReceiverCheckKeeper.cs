// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.Inlining.ReceiverDereferences;

// A callvirt checks its receiver before the callee runs, and a callee that first passes its instance on to another of its
// methods, as a dictionary's TryGetValue does, makes that call without a check: C# calls a method on `this` with call. As a
// callvirt that call checks the same reference with nothing but pure pushes before it, so the callee inlined for a callvirt
// throws where the callvirt would have, and whatever proves a receiver not null proves this one too. A call of a virtual
// method stays, for a callvirt could reach an override.
internal sealed class ReceiverCheckKeeper(ICalledMethodResolver calledMethods, IRuntimeIntrinsicRegistry intrinsics) : IReceiverCheckKeeper
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly IRuntimeIntrinsicRegistry _intrinsics = intrinsics ?? throw new ArgumentNullException(nameof(intrinsics));

    public CilMethodBody? Keep(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Instructions;
        var pushes = instructions.TakeWhile(static instruction => instruction.Operation is
            CilOperation.Nop or CilOperation.LoadArgument or CilOperation.LoadInt32 or CilOperation.LoadNull).ToArray();
        var call = instructions[pushes.Length];
        if (call.Operation != CilOperation.Call || _calledMethods.Resolve(call) is not { } called || !CanCheck(called) ||
            body.ExceptionRegions.Any(region => region.Protects(call.Offset)))
        {
            return null;
        }
        var arguments = pushes.Where(static push => push.Operation != CilOperation.Nop).TakeLast(called.ArgumentCount).ToArray();
        // Of what may be pushed here only an argument has an index.
        return arguments.Length == called.ArgumentCount && arguments[0].Operand is CilOperand.Index { Value: 0 }
            ? body with { Instructions = instructions.SetItem(pushes.Length, call with { Operation = CilOperation.CallVirtual }) }
            : null;
    }

    private bool CanCheck(MethodInstanceModel called) =>
        called.Definition is { IsStatic: false, IsVirtual: false, HasManagedBody: true } definition &&
        !called.DeclaringType.IsValueType && !_intrinsics.TryGetIntrinsic(definition.Key, out _);
}
