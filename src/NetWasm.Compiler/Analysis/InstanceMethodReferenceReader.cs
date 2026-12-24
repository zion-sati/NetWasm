// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Analysis.NullChecks;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// The ways a body reaches an instance method of a reference type other than newobj, which whole-program proofs about
// the object a method receives judge (with what delegates and member execution invoke, IInvokedMethodReader).
internal sealed class InstanceMethodReferenceReader(ICalledMethodResolver calledMethods) : IInstanceMethodReferenceReader
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));

    public IEnumerable<(int Index, MethodInstanceModel Target)> Read(CilMethodBody body)
    {
        for (var index = 0; index < body.Instructions.Length; index++)
        {
            var instruction = body.Instructions[index];
            var target = instruction.Operation switch
            {
                CilOperation.Call or CilOperation.CallVirtual or CilOperation.LoadFunction or
                    CilOperation.LoadVirtualFunction => _calledMethods.Resolve(instruction),
                // A method handle reaches reflection, which can invoke the method on any object.
                CilOperation.LoadMethodToken => ((CilOperand.MethodInstance)instruction.Operand!).Value,
                _ => null,
            };
            if (target is not null && ConstructorReceivers.IsClassInstanceMethod(target))
            {
                yield return (index, target);
            }
        }
    }
}
