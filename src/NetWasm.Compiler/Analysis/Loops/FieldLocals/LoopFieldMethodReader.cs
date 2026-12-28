// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.FieldLocals;

// Follows only the struct locals a loop addresses, or the objects whose fields it reads, through the whole method: what is kept
// ahead of the loop is as good in it. `push` is what puts the address or the object on the stack.
internal sealed class LoopFieldMethodReader(
    IControlFlowGraphBuilder graphs,
    ITypedStackValidator stacks,
    IHandlerInstructionFinder handlers,
    IStructFieldUseReader uses,
    IPassedAddressResolver passed,
    IEarliestReturnFinder returns,
    ILoopFieldOwnerFinder owners,
    CilOperation push) : ILoopFieldMethodReader
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));
    private readonly IHandlerInstructionFinder _handlers = handlers ?? throw new ArgumentNullException(nameof(handlers));
    private readonly IStructFieldUseReader _uses = uses ?? throw new ArgumentNullException(nameof(uses));
    private readonly IPassedAddressResolver _passed = passed ?? throw new ArgumentNullException(nameof(passed));
    private readonly IEarliestReturnFinder _returns = returns ?? throw new ArgumentNullException(nameof(returns));
    private readonly ILoopFieldOwnerFinder _owners = owners ?? throw new ArgumentNullException(nameof(owners));

    public LoopFieldMethod? Read(CilMethodBody body, MethodBranchLayout layout, IReadOnlyList<RoslynLoop> loops)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(loops);
        var found = _owners.Find(body, layout, loops);
        if (found.IsEmpty) return null;
        ImmutableArray<StructFieldUse> uses =
            [.. _uses.Read(body, push, found.ToDictionary(static owner => owner.Local, static owner => owner.Type)).Select(_passed.Resolve)];
        return new(
            body,
            layout,
            loops,
            _handlers.Find(body),
            _stacks.Validate(_graphs.Build(body)).InstructionEntryStacks,
            uses.GroupBy(static use => use.Instruction).ToDictionary(static at => at.Key, static at => at.ToImmutableArray()),
            uses.GroupBy(static use => use.Variable).ToDictionary(static of => of.Key, static of => of
                .Where(static use => use.Kind == StructFieldUseKind.Kept).Select(static use => use.Instruction).ToImmutableArray()),
            _returns.Find(layout, body.ExceptionRegions),
            found.ToDictionary(static owner => owner.Local, static owner => owner.Loops));
    }
}
