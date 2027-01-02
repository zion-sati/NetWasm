// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Queries;

// The objects a method makes for itself whose constructors do more than fill them.
internal sealed class WorkingConstructionReader(IWorkingConstructorReader constructors, IStayingObjectReader staying) : IQueryCallReader
{
    private readonly IWorkingConstructorReader _constructors = constructors ?? throw new ArgumentNullException(nameof(constructors));
    private readonly IStayingObjectReader _staying = staying ?? throw new ArgumentNullException(nameof(staying));

    public ImmutableArray<QueryCalls> Read(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Instructions;
        var working = Enumerable.Range(0, instructions.Length).Where(index => _constructors.Read(instructions[index]) is not null).ToArray();
        return [.. _staying.Read(body, working).Select(made => new QueryCalls([instructions[made].Offset], [instructions[made].LineOffset]))];
    }
}
