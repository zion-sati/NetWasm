// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.Inlining;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

// The calls the method's new objects are passed to, inlined as deep as they go, whether or not an object is gone then.
internal sealed class PassedObjectRounds(
    IPassedObjectInliner passed, IReplaceableConstructionReader constructions, int budget) : IInliningRounds
{
    private readonly IPassedObjectInliner _passed = passed ?? throw new ArgumentNullException(nameof(passed));
    private readonly IReplaceableConstructionReader _constructions = constructions ?? throw new ArgumentNullException(nameof(constructions));

    public CilMethodBody Inline(ManagedMethodBody method)
    {
        ArgumentNullException.ThrowIfNull(method);
        var body = method.ControlFlow.Graph.MethodBody;
        return body.Instructions.Any(instruction => _constructions.Read(instruction) is not null)
            ? _passed.Inline(method.Method, body, budget, FusionStep.MaximumDepth).Body ?? body
            : body;
    }
}
