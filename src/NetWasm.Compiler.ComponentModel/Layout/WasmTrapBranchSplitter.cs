// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.ComponentModel.Merging;

namespace NetWasm.Compiler.ComponentModel.Layout;

/// <summary>
/// Splits each branch that wasm-opt joined from several checks back into one branch a check, where the target can only
/// trap and the loop around it changes a check: <c>a; b; i32.or; br_if L</c> becomes <c>a; br_if L; b; br_if L</c>.
/// </summary>
/// <remarks>
/// At the presets that shrink, wasm-opt's remove-unused-brs joins neighboring br_ifs to one target, which saves a byte.
/// An array access of two dimensions checks both and then takes one branch. The engine fuses a comparison with the
/// branch right after it into two instructions that are never taken; joined, it materializes each comparison's result,
/// ors them and tests the result: five on arm64 for two checks. An inner product over double[,] ran 1.21 times as long.
/// It runs after the last wasm-opt pass, which would join the checks again.
/// </remarks>
public sealed class WasmTrapBranchSplitter(
    IWasmOffsetSectionGuard sections,
    IWasmTrapBranchSplitPlanner planner,
    IWasmCodeSectionRebuilder rebuilder) : IWasmTrapBranchSplitter
{
    private readonly IWasmOffsetSectionGuard _sections = sections ?? throw new ArgumentNullException(nameof(sections));
    private readonly IWasmTrapBranchSplitPlanner _planner = planner ?? throw new ArgumentNullException(nameof(planner));
    private readonly IWasmCodeSectionRebuilder _rebuilder = rebuilder ?? throw new ArgumentNullException(nameof(rebuilder));

    public WasmTrapBranchSplitResult Split(byte[] coreModule)
    {
        ArgumentNullException.ThrowIfNull(coreModule);
        var parsed = WasmMergeModule.Parse(new WasmMergeInput("core module", coreModule));
        _sections.Check(coreModule, parsed.CustomSections);
        var splits = 0;
        var bodies = new byte[]?[parsed.Bodies.Count];
        var instructions = new List<WasmBodyInstruction>();
        for (var index = 0; index < bodies.Length; index++)
        {
            instructions.Clear();
            WasmBodyInstructionReader.Read(coreModule, parsed.Bodies[index], instructions);
            var edits = _planner.Plan(coreModule, instructions);
            if (edits.Count == 0) continue;
            bodies[index] = Apply(coreModule, parsed.Bodies[index], edits);
            foreach (var edit in edits) splits += edit.Removed;
        }
        return splits == 0 ? new(coreModule, 0) : new(_rebuilder.Rebuild(coreModule, parsed.Bodies, bodies), splits);
    }

    private static byte[] Apply(byte[] coreModule, WasmMergeRange body, IReadOnlyList<WasmBodyEdit> edits)
    {
        var written = new WasmMergeSink(body.Length + edits.Count * 2);
        var at = body.Start;
        foreach (var edit in edits)
        {
            written.Write(coreModule.AsSpan(at, edit.Offset - at));
            written.Write(edit.Inserted);
            at = edit.Offset + edit.Removed;
        }
        written.Write(coreModule.AsSpan(at, body.Start + body.Length - at));
        return written.ToArray();
    }
}
