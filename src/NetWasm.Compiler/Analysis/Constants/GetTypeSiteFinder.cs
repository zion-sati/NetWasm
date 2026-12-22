// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// The GetType calls a reference value's static type can name: just after the instruction that pushes `this`, an argument or
// a local, not branched to, on a reference type that is no array or by-reference.
internal sealed class GetTypeSiteFinder(IReceiverStaticTypeReader receivers, IBranchTargetFinder branchTargets) : IGetTypeSiteFinder
{
    private readonly IReceiverStaticTypeReader _receivers = receivers ?? throw new ArgumentNullException(nameof(receivers));
    private readonly IBranchTargetFinder _branchTargets = branchTargets ?? throw new ArgumentNullException(nameof(branchTargets));

    public GetTypeSiteSet Find(ReachableProgram program)
    {
        ArgumentNullException.ThrowIfNull(program);
        var methods = ImmutableArray.CreateBuilder<GetTypeMethodSites>();
        var types = new Dictionary<string, int>(StringComparer.Ordinal);
        var distinct = ImmutableArray.CreateBuilder<CliTypeIdentity>();
        foreach (var method in program.Methods.Values.Concat(program.ConstructedMethods.Values)
            .DistinctBy(body => body.Method.CanonicalName, StringComparer.Ordinal))
        {
            var instructions = method.Body.Instructions;
            IReadOnlySet<int>? targets = null;
            ImmutableArray<GetTypeSite>.Builder? found = null;
            for (var index = 1; index < instructions.Length; index++)
            {
                if (instructions[index] is not { Operation: CilOperation.GetObjectType, Operand: CilOperand.None } getType) continue;
                targets ??= _branchTargets.Find(instructions);
                if (targets.Contains(getType.Offset) ||
                    _receivers.Read(method.Method, method.Body, instructions[index - 1]) is not { } type ||
                    type.IsValueType || type.ContainsGenericParameters ||
                    type.Shape is CliTypeShape.SzArray or CliTypeShape.ManagedByReference)
                {
                    continue;
                }
                if (types.TryAdd(type.CanonicalName, distinct.Count)) distinct.Add(type);
                (found ??= ImmutableArray.CreateBuilder<GetTypeSite>()).Add(new(index, types[type.CanonicalName]));
            }
            if (found is not null) methods.Add(new(method, targets!, found.ToImmutable()));
        }
        return new(methods.ToImmutable(), distinct.ToImmutable());
    }
}
