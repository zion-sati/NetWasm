// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.Devirtualization.ExactReceivers;

internal sealed class ExactTargetResolver(IDispatchTargetResolver dispatchTargets, ICalleeMethodBodyReader methodBodies) : IExactTargetResolver
{
    private readonly IDispatchTargetResolver _dispatchTargets = dispatchTargets ?? throw new ArgumentNullException(nameof(dispatchTargets));
    private readonly ICalleeMethodBodyReader _methodBodies = methodBodies ?? throw new ArgumentNullException(nameof(methodBodies));
    // The dispatch resolver caches without locking; methods are optimized in parallel.
    private readonly object _dispatchLock = new();

    public MethodInstanceModel? Resolve(MethodInstanceModel declaration, CliTypeIdentity receiver)
    {
        DispatchTargetModel? target;
        lock (_dispatchLock)
        {
            target = _dispatchTargets.Resolve(declaration, receiver);
        }
        if (target?.Method is not { Definition.HasManagedBody: true } implementation ||
            receiver.Shape == CliTypeShape.SzArray &&
            (!implementation.Definition.IsStatic ||
                !_methodBodies.TryReadMethodBody(implementation, out var implementationBody) ||
                !ReadsTheArrayLengthFirst(implementationBody)))
        {
            return null;
        }
        return implementation;
    }

    // The helper's first effect, after pushing arguments and constants, reads
    // the length of the array it was passed, which throws for null as the
    // interface call would have.
    private static bool ReadsTheArrayLengthFirst(CilMethodBody helper)
    {
        var operations = helper.Instructions.Where(static instruction => instruction.Operation != CilOperation.Nop).ToArray();
        var effect = Array.FindIndex(operations, static instruction =>
            instruction.Operation is not (CilOperation.LoadArgument or CilOperation.LoadInt32 or CilOperation.LoadNull));
        return effect > 0 &&
            operations[effect].Operation == CilOperation.LoadArrayLength &&
            operations[effect - 1].Operation == CilOperation.LoadArgument &&
            ((CilOperand.Index)operations[effect - 1].Operand).Value == 0;
    }
}
