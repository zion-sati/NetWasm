// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.ComponentModel.Merging;

namespace NetWasm.Compiler.ComponentModel.Layout;

/// <summary>
/// Applies the plan of each function body (<see cref="IWasmHeldValuePlanner"/>). A memory that threads share is left
/// alone: another thread may write a place between two steps of a loop.
/// </summary>
public sealed class WasmHeldValues(
    IWasmOffsetSectionGuard sections,
    IWasmLinearMemoryReader memories,
    IWasmFunctionSignatureReader signatures,
    IWasmHeldValuePlanner planner,
    IWasmCodeSectionRebuilder rebuilder) : IWasmHeldValues
{
    private readonly IWasmOffsetSectionGuard _sections = sections ?? throw new ArgumentNullException(nameof(sections));
    private readonly IWasmLinearMemoryReader _memories = memories ?? throw new ArgumentNullException(nameof(memories));
    private readonly IWasmFunctionSignatureReader _signatures = signatures ?? throw new ArgumentNullException(nameof(signatures));
    private readonly IWasmHeldValuePlanner _planner = planner ?? throw new ArgumentNullException(nameof(planner));
    private readonly IWasmCodeSectionRebuilder _rebuilder = rebuilder ?? throw new ArgumentNullException(nameof(rebuilder));

    public WasmHeldValueResult Hold(byte[] coreModule, bool keepsTraps)
    {
        ArgumentNullException.ThrowIfNull(coreModule);
        if (_memories.Read(coreModule) is not { IsShared: false } memory) return new(coreModule, 0);
        var parsed = WasmMergeModule.Parse(new WasmMergeInput("core module", coreModule));
        _sections.Check(coreModule, parsed.CustomSections);
        var types = _signatures.Read(coreModule, parsed.Types);
        var held = 0;
        var bodies = new byte[]?[parsed.Bodies.Count];
        var instructions = new List<WasmBodyInstruction>();
        for (var index = 0; index < bodies.Length; index++)
        {
            instructions.Clear();
            WasmBodyInstructionReader.Read(coreModule, parsed.Bodies[index], instructions);
            var locals = Locals(coreModule, parsed.Bodies[index]);
            var plan = _planner.Plan(
                coreModule, instructions, (uint)types[parsed.Functions[index]].Parameters.Length + locals.Count, memory.Is64, keepsTraps);
            if (plan.Held == 0) continue;
            bodies[index] = WasmBodyEditor.Apply(coreModule, parsed.Bodies[index], [.. Declare(locals, plan.Locals), .. plan.Edits]);
            held += plan.Held;
        }
        return held == 0 ? new(coreModule, 0) : new(_rebuilder.Rebuild(coreModule, parsed.Bodies, bodies), held);
    }

    // The edits that declare the added locals after the body's own.
    private static IEnumerable<WasmBodyEdit> Declare(DeclaredLocals declared, IReadOnlyList<byte> added)
    {
        var groups = new WasmMergeSink(8);
        groups.Unsigned(declared.Groups + (uint)added.Count);
        yield return new(declared.Start, declared.First - declared.Start, groups.ToArray());
        var types = new WasmMergeSink(added.Count * 2);
        foreach (var type in added)
        {
            types.Unsigned(1);
            types.Byte(type);
        }
        yield return new(declared.End, 0, types.ToArray());
    }

    private static DeclaredLocals Locals(byte[] coreModule, WasmMergeRange body)
    {
        var at = body.Start;
        var groups = WasmMergeRead.Unsigned(coreModule, ref at);
        var first = at;
        var count = 0u;
        for (var group = 0u; group < groups; group++)
        {
            count += WasmMergeRead.Unsigned(coreModule, ref at);
            _ = WasmValueType.Read(coreModule, ref at);
        }
        return new(body.Start, first, at, groups, count);
    }

    // Where a body's local declarations start, where the first group does and where they end, with their groups and locals.
    private readonly record struct DeclaredLocals(int Start, int First, int End, uint Groups, uint Count);
}
