// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// Records in each body the fields it loads that never hold null (INeverNullFieldFinder) as CilMethodBody.NonNullFields,
// so the null-check proofs need not check what such a load gives: a List<T> loop then tests its _items once a list, not
// once an element. Every round answers again from the program as it stands, and a
// body whose fields change, either way, drops its proof (ArrayBoundsProof) and is proved again from its instructions:
// a proof keeps what it proved while it describes the instructions, and the fields are not part of what it describes,
// so a field a later round no longer finds never-null leaves no check out.
internal sealed class NeverNullFieldProgramReducer(INeverNullFieldFinder finder) : IReachableProgramReducer
{
    private readonly INeverNullFieldFinder _finder = finder ?? throw new ArgumentNullException(nameof(finder));

    public ImmutableDictionary<string, CilMethodBody> Reduce(ReachableProgram program, ReachabilityRoots roots)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(roots);
        var never = _finder.Find(program);
        var result = ImmutableDictionary.CreateBuilder<string, CilMethodBody>(StringComparer.Ordinal);
        foreach (var method in program.Methods.Values.Concat(program.ConstructedMethods.Values)
            .DistinctBy(static body => body.Method.CanonicalName))
        {
            var body = method.ControlFlow.Graph.MethodBody;
            var marked = never.IsEmpty
                ? []
                : body.Instructions
                    .Where(static instruction => instruction.Operation is CilOperation.LoadField or CilOperation.LoadStaticField)
                    .Select(static instruction => CilOperands.FieldKey(instruction.Operand))
                    .Where(never.Contains)
                    .ToImmutableHashSet();
            if (marked.SetEquals(body.NonNullFields)) continue;
            result.Add(method.Method.CanonicalName, body with { NonNullFields = marked, ArrayBoundsProof = null });
        }
        return result.ToImmutable();
    }
}
