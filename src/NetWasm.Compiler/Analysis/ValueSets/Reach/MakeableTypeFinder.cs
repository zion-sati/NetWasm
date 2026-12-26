// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.Reach;

internal sealed class MakeableTypeFinder(ICalledMethodResolver calls) : IMakeableTypeFinder
{
    private readonly ICalledMethodResolver _calls = calls ?? throw new ArgumentNullException(nameof(calls));

    public IReadOnlySet<CliTypeIdentity> Find(IEnumerable<ManagedMethodBody> bodies)
    {
        ArgumentNullException.ThrowIfNull(bodies);
        var types = new HashSet<CliTypeIdentity>();
        foreach (var body in bodies)
        {
            foreach (var instruction in body.Body.Instructions)
            {
                if (instruction.Operation == CilOperation.NewObject && _calls.Resolve(instruction) is { DeclaringType: { IsValueType: false } made })
                    types.Add(made);
            }
        }
        return types;
    }
}
