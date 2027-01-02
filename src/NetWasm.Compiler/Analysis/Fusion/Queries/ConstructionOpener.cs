// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Queries;

// A constructor's call then stands by itself after the object's creation, for the fusion to inline like any other call the
// object is passed to.
internal sealed class ConstructionOpener(IWorkingConstructorReader constructors, IPlannedCallWriter constructions) : ICallOpener
{
    private readonly IWorkingConstructorReader _constructors = constructors ?? throw new ArgumentNullException(nameof(constructors));
    private readonly IPlannedCallWriter _constructions = constructions ?? throw new ArgumentNullException(nameof(constructions));

    public CilMethodBody? Open(MethodInstanceModel method, CilMethodBody body, ImmutableHashSet<int> calls)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(calls);
        ImmutableArray<ObjectCall> made =
        [
            .. Enumerable.Range(0, body.Instructions.Length).Where(index => calls.Contains(body.Instructions[index].Offset))
                .Select(index => (Index: index, Constructor: _constructors.Read(body.Instructions[index])))
                .Where(static construction => construction.Constructor is not null)
                .Select(static construction => new ObjectCall(construction.Index, construction.Constructor!, 0) { Constructs = true }),
        ];
        return made.IsEmpty ? null : _constructions.Write(body, made).Body;
    }
}
