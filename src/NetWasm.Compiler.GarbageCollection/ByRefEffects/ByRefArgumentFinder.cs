// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection.ByRefEffects;

internal sealed class ByRefArgumentFinder(IArgumentTypeReader arguments) : IByRefArgumentFinder
{
    private readonly IArgumentTypeReader _arguments = arguments ?? throw new ArgumentNullException(nameof(arguments));

    public ImmutableHashSet<int> Find(ManagedMethodBody method)
    {
        var candidates = method.Body.Instructions
            .Where(instruction => instruction.Operation ==
                CilOperation.LoadArgumentAddress)
            .Select(instruction => ((CilOperand.Index)instruction.Operand).Value)
            .ToImmutableHashSet()
            .ToBuilder();
        var count = method.Method.ArgumentCount;
        for (var index = 0; index < count; index++)
        {
            if (_arguments.Read(method, index).StackKind == CliValueKind.ManagedAddress)
            {
                candidates.Add(index);
            }
        }
        return candidates.ToImmutable();
    }
}
