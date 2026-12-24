// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.Loops;

// The method's facts every loop the read hoister looks at reads: its branch layout, its instructions' field effects,
// and the slots and fields something takes the address of; with each loop's skippable instructions, kept as they are
// asked for.
internal sealed class ReadHoistingMethod
{
    internal ReadHoistingMethod(CilMethodBody body, MethodBranchLayout layout, IFieldLoadEffects effects, bool[] handlers,
        HashSet<Slot> exposed, ISkippableLoopInstructionFinder skippable, ISlotDeclaredTypeReader slots)
    {
        Body = body;
        Layout = layout;
        Effects = effects;
        Instructions = body.Instructions;
        Sequence = new(Instructions);
        var instructions = Instructions;
        _handlers = handlers;
        _skippable = skippable;
        _slots = slots;
        ExceptionEntries = body.ExceptionRegions
            .SelectMany(static region => (int?[])(region.Kind switch
            {
                CilExceptionRegionKind.Catch => [region.HandlerOffset],
                CilExceptionRegionKind.Filter => [region.FilterOffset, region.HandlerOffset],
                _ => [],
            }))
            .OfType<int>()
            .ToHashSet();
        Exposed = exposed;
        Addressed = instructions
            .Where(static instruction => instruction.Operation is CilOperation.LoadFieldAddress or CilOperation.LoadStaticFieldAddress)
            .Select(static instruction => CilOperands.FieldKey(instruction.Operand))
            .ToHashSet();
    }

    internal CilMethodBody Body { get; }
    internal MethodBranchLayout Layout { get; }
    internal IFieldLoadEffects Effects { get; }
    internal ImmutableArray<CilInstruction> Instructions { get; }
    // The instructions read past nops.
    internal InstructionSequence Sequence { get; }
    internal HashSet<int> ExceptionEntries { get; }
    internal HashSet<Slot> Exposed { get; }
    internal HashSet<EntityKey> Addressed { get; }

    private readonly bool[] _handlers;
    private readonly ISkippableLoopInstructionFinder _skippable;
    private readonly ISlotDeclaredTypeReader _slots;
    private readonly Dictionary<int, bool[]> _rare = [];

    // Whether an iteration that goes on may skip the instruction.
    internal bool Rare(RoslynLoop loop, int index)
    {
        if (!_rare.TryGetValue(loop.Jump, out var rare))
        {
            _rare[loop.Jump] = rare = _skippable.Find(Layout.Targets, _handlers, loop.Jump, loop.End);
        }
        return rare[index - loop.Jump - 1];
    }

    // Runs of the same instructions, which compute the same value ahead of the loop.
    internal IEqualityComparer<(int Start, int End)> SameRuns => _sameRuns ??= new LoopInvariantReadHoister.SameInstructions(Instructions);

    private LoopInvariantReadHoister.SameInstructions? _sameRuns;

    // The slot's declared type (ISlotDeclaredTypeReader).
    internal CliTypeIdentity? SlotType(Slot slot) => _slots.Read(Body, slot);

    // A volatile static read keeps its place (unaligned. cannot prefix one). A loop's reads follow its entry jump, so
    // an instruction comes before each.
    internal bool Volatile(int index) => Instructions[index - 1].Operation == CilOperation.Volatile;
}
