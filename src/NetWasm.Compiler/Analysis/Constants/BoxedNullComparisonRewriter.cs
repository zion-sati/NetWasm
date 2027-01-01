// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// `value is null` on a type parameter compiles to box and a null test, whose answer needs no object once the parameter
// is a value type. The value is still evaluated.
internal sealed class BoxedNullComparisonRewriter(
    IControlFlowGraphBuilder graphs,
    IBoxPresenceReader presences,
    IBoxedNullTestFolder nullTests) : IMethodRewriteRule
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly IBoxPresenceReader _presences = presences ?? throw new ArgumentNullException(nameof(presences));
    private readonly IBoxedNullTestFolder _nullTests = nullTests ?? throw new ArgumentNullException(nameof(nullTests));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var graph = _graphs.Build(body);
        var rewritten = body.Instructions.ToDictionary(instruction => instruction.Offset);
        var changed = false;
        foreach (var block in graph.Blocks)
        {
            var operations = block.Instructions.Where(instruction => instruction.Operation != CilOperation.Nop).ToImmutableArray();
            for (var index = 0; index + 1 < operations.Length; index++)
            {
                changed |= _presences.Read(operations, index) is { } presence &&
                    _nullTests.TryFold(operations, index, index + 1, presence, rewritten);
            }
        }

        return changed ? body with { Instructions = [.. body.Instructions.Select(instruction => rewritten[instruction.Offset])] } : body;
    }
}
