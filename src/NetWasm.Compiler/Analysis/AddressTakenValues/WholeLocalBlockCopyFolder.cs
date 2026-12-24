// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis.AddressTakenValues.BlockCopies;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressTakenValues;

internal interface IWholeLocalBlockCopyFolder
{
    CilMethodBody Rewrite(CilMethodBody body);
}

// A block copy of exactly a value-type local's size from one local of that type
// to another, as Unsafe.CopyBlock(&destination, &source, sizeof(T)) inlines,
// copies the local, as RyuJIT morphs it into a struct assignment: cpblk becomes
// ldloc and stloc, and the addresses that fed it go, through the conversions
// and the inliner's temporaries that carried them, so neither local stays
// addressable for it. The size is sizeof of the locals' type, or a constant
// equal to the size of a primitive, a vector or a struct without instance
// fields that declares its size. Runs after idempotent loop collapse, which
// recognizes the block copy a loop repeats. A destination the copy alone
// stores, read only later in the copy's block, reads the source instead, so
// the copy goes, as Roslyn keeps such a temporary on the stack: a struct local
// lives in frame memory, where no Wasm pass removes a dead copy.
internal sealed class WholeLocalBlockCopyFolder(
    IControlFlowGraphBuilder graphs,
    ITypedStackValidator stacks,
    ISlotAccessCounter accessCounter,
    ICopyOperandReader operands,
    ICopyCoverageChecker coverage,
    ICopyPropagator propagator,
    bool enabled) : IWholeLocalBlockCopyFolder
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));
    private readonly ISlotAccessCounter _accessCounter = accessCounter ?? throw new ArgumentNullException(nameof(accessCounter));
    private readonly ICopyOperandReader _operands = operands ?? throw new ArgumentNullException(nameof(operands));
    private readonly ICopyCoverageChecker _coverage = coverage ?? throw new ArgumentNullException(nameof(coverage));
    private readonly ICopyPropagator _propagator = propagator ?? throw new ArgumentNullException(nameof(propagator));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (!enabled || !body.Instructions.Any(static instruction => instruction.Operation == CilOperation.CopyBlock))
        {
            return body;
        }

        var instructions = body.Instructions;
        var entryStacks = _stacks.Validate(_graphs.Build(body)).InstructionEntryStacks;
        var scan = new CopyScan(new StackSlotProducers(body, entryStacks), instructions, _accessCounter.Count(instructions));
        List<CilInstruction>[]? replacements = null;
        var removed = new HashSet<int>();
        var folded = new HashSet<int>();
        for (var index = 0; index < instructions.Length; index++)
        {
            if (instructions[index].Operation != CilOperation.CopyBlock ||
                !entryStacks.TryGetValue(instructions[index].Offset, out var stack) || stack.Length < 3)
            {
                continue;
            }
            // A prefix has the copy's stack; its operands are found from it.
            var consumer = index > 0 && instructions[index - 1].Operation is CilOperation.Unaligned or CilOperation.Volatile
                ? index - 1
                : index;
            if (_operands.Read(scan, consumer, stack.Length) is not { } copy ||
                copy.Destination == copy.Source ||
                (uint)copy.Destination >= (uint)body.LocalSignatureTypes.Length ||
                body.LocalSignatureTypes[copy.Destination] is not { IsValueType: true } type ||
                !type.Equals(body.LocalSignatureTypes[copy.Source]) ||
                !_coverage.Check(copy.Length, type) ||
                copy.Chain.Any(removed.Contains) ||
                // A volatile copy stays one: it must not be merged with or moved past other accesses.
                instructions[consumer].Operation == CilOperation.Volatile)
            {
                continue;
            }
            replacements ??= [.. instructions.Select(static instruction => new List<CilInstruction> { instruction })];
            // A branch to a removed instruction lands on the one after it.
            foreach (var at in copy.Chain)
            {
                removed.Add(at);
                replacements[at] = [];
            }
            if (index > 0 && instructions[index - 1].Operation == CilOperation.Unaligned)
            {
                replacements[index - 1] = [];
            }
            replacements[index] =
            [
                instructions[index] with { Operation = CilOperation.LoadLocal, Operand = new CilOperand.Index(copy.Source) },
                new CilInstruction(0, 1, CilOperation.StoreLocal, new CilOperand.Index(copy.Destination)),
            ];
            folded.Add(copy.Destination);
        }
        return replacements is null ? body : _propagator.Propagate(RenumberedInstructions.Splice(body, replacements), folded);
    }
}
