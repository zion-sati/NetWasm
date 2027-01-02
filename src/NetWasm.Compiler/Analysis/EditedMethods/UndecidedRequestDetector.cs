// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Analysis.RuntimeAsync;
using NetWasm.Compiler.Analysis.RuntimeAsync.VirtualDirectCalls;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.EditedMethods;

/// <summary>
/// An await of a virtual call asks the override that runs to take the call directly. The request stays where every override is
/// lowered and goes where none is. Where both kinds are, the others must decline it, and where the receiver flow leaves some of
/// them out, only the flow tells which are left.
/// </summary>
internal sealed class UndecidedRequestDetector(IVirtualCallTargetFinder targets, bool flowLeavesTargetsOut) : IUndecidedBodyDetector
{
    private readonly IVirtualCallTargetFinder _targets = targets ?? throw new ArgumentNullException(nameof(targets));

    public bool Detect(ManagedMethodBody method, ReachableProgram alone, EditedProgram program)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(alone);
        var instructions = method.Body.Instructions;
        return Enumerable.Range(0, instructions.Length)
            .Where(index => RuntimeAsyncVirtualRequest.Is(instructions[index]))
            .Select(index => _targets.Find(alone, method, instructions[index + 1])?.ToArray() ?? [])
            .Any(targets => targets.Any(static target => target.Definition.IsRuntimeAsync) &&
                (flowLeavesTargetsOut || targets.Any(static target => !target.Definition.IsRuntimeAsync)));
    }
}
