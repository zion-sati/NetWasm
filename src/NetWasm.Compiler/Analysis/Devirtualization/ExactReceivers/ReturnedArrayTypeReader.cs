// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.Devirtualization.ExactReceivers;

// The SZ array type a directly called method returns, when it is declared
// to return an interface but each of its returns reads an array field or
// creates an array, as a property over an array does; a call the inliner
// keeps, because it initializes a class or is marked NoInlining, still
// returns that array.
internal sealed class ReturnedArrayTypeReader(ICalleeMethodBodyReader methodBodies, IDeclaredArrayTypeReader declared, INonFallthroughEntryFinder entries) : IReturnedArrayTypeReader
{
    private readonly ICalleeMethodBodyReader _methodBodies = methodBodies ?? throw new ArgumentNullException(nameof(methodBodies));
    private readonly IDeclaredArrayTypeReader _declared = declared ?? throw new ArgumentNullException(nameof(declared));
    private readonly INonFallthroughEntryFinder _entries = entries ?? throw new ArgumentNullException(nameof(entries));

    public CliTypeIdentity? Read(MethodInstanceModel method)
    {
        if (method.Signature.ReturnSignatureType.StackKind != CliValueKind.ManagedReference ||
            !method.Definition.HasManagedBody || method.Definition.IsVirtual && !method.Definition.IsFinal)
        {
            return null;
        }
        if (!_methodBodies.TryReadMethodBody(method, out var body))
        {
            return null;
        }
        var instructions = body.Instructions;
        var entries = _entries.Find(body);
        CliTypeIdentity? returned = null;
        for (var index = 0; index < instructions.Length; index++)
        {
            if (instructions[index].Operation != CilOperation.Return)
            {
                continue;
            }
            // The value comes from the instruction before, unless a branch
            // reaches the return with another.
            var producer = index - 1;
            while (producer >= 0 && instructions[producer].Operation == CilOperation.Nop)
            {
                producer--;
            }
            if (producer < 0 ||
                Enumerable.Range(producer + 1, index - producer).Any(next => entries.Contains(instructions[next].Offset)) ||
                instructions[producer].Operation is not (CilOperation.LoadStaticField or CilOperation.LoadField or CilOperation.NewArray) ||
                ClosedSzArray.Of(_declared.Read(instructions[producer])) is not { } type ||
                returned is not null && !returned.Equals(type))
            {
                return null;
            }
            returned = type;
        }
        return returned;
    }
}
