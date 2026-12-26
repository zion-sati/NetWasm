// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.FieldLocals;

// Follows only the struct locals a loop addresses, through the whole method: an address kept ahead of the loop is as good
// in it.
internal sealed class LoopFieldMethodReader(
    IControlFlowGraphBuilder graphs,
    ITypedStackValidator stacks,
    IHandlerInstructionFinder handlers,
    IStructFieldUseReader uses,
    IPassedAddressResolver passed,
    IEarliestReturnFinder returns) : ILoopFieldMethodReader
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));
    private readonly IHandlerInstructionFinder _handlers = handlers ?? throw new ArgumentNullException(nameof(handlers));
    private readonly IStructFieldUseReader _uses = uses ?? throw new ArgumentNullException(nameof(uses));
    private readonly IPassedAddressResolver _passed = passed ?? throw new ArgumentNullException(nameof(passed));
    private readonly IEarliestReturnFinder _returns = returns ?? throw new ArgumentNullException(nameof(returns));

    public LoopFieldMethod? Read(CilMethodBody body, MethodBranchLayout layout, IReadOnlyList<RoslynLoop> loops)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(loops);
        var addressed = loops
            .SelectMany(static loop => Enumerable.Range(loop.Jump + 1, loop.End - loop.Jump))
            .Select(index => body.Instructions[index] is
            {
                Operation: CilOperation.LoadLocalAddress,
                Operand: CilOperand.Index { Value: var local },
            } && body.LocalSignatureTypes[local].StackKind == CliValueKind.ValueType ? local : -1)
            .Where(static local => local >= 0)
            .Distinct()
            .ToDictionary(static local => local, local => body.LocalSignatureTypes[local]);
        if (addressed.Count == 0) return null;
        ImmutableArray<StructFieldUse> uses = [.. _uses.Read(body, CilOperation.LoadLocalAddress, addressed).Select(_passed.Resolve)];
        return new(
            body,
            layout,
            loops,
            _handlers.Find(body),
            _stacks.Validate(_graphs.Build(body)).InstructionEntryStacks,
            uses.GroupBy(static use => use.Instruction).ToDictionary(static at => at.Key, static at => at.ToImmutableArray()),
            uses.GroupBy(static use => use.Variable).ToDictionary(static of => of.Key, static of => of
                .Where(static use => use.Kind == StructFieldUseKind.Kept).Select(static use => use.Instruction).ToImmutableArray()),
            _returns.Find(layout, body.ExceptionRegions));
    }
}
