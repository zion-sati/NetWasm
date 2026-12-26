// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Constants;

internal sealed class ProgramQueryCallFinder(IProgramQueryCallClassifier calls) : IProgramQueryCallFinder
{
    private readonly IProgramQueryCallClassifier _calls = calls ?? throw new ArgumentNullException(nameof(calls));

    public ImmutableArray<ManagedMethodBody> Find(ReachableProgram program)
    {
        ArgumentNullException.ThrowIfNull(program);
        return
        [
            .. program.Methods.Values.Concat(program.ConstructedMethods.Values)
                .DistinctBy(body => body.Method.CanonicalName, StringComparer.Ordinal)
                .Where(body => body.Body.Instructions.Any(_calls.Calls)),
        ];
    }
}
