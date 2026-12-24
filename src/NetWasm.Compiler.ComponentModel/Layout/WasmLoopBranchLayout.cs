// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ComponentModel.Merging;

namespace NetWasm.Compiler.ComponentModel.Layout;

public interface IWasmLoopBranchLayout
{
    WasmLoopBranchLayoutResult LayOut(byte[] coreModule);
}

public sealed record WasmLoopBranchLayoutResult(byte[] Module, WasmLoopBranchLayoutCounts Counts);

/// <summary>
/// Lays out a final core module's loops so that an iteration's forward branches fall through and its back edge is its
/// only taken jump.
/// </summary>
/// <remarks>
/// <para>
/// The rule. (1) A br_if that leaves a loop becomes an if arm that only it enters: <c>br_if L</c> becomes <c>if; br
/// L+1; end</c>, its values carried through locals; unless the code where it lands can only trap
/// (<see cref="WasmTrapTargets"/>). (2) A loop whose body ends in a two-armed if, a short straight-line test and
/// <c>br_if 0</c> takes the test into the end of each arm that reaches it: <c>if A else B end; T; br_if 0</c> becomes
/// <c>if A T br_if 1 else B T br_if 1 end</c>, for tests of at most
/// <see cref="WasmLoopBodyPlanner.MaxCopiedTestBytes"/> bytes.
/// </para>
/// <para>
/// The reason. A loop's speed, once its work fits the core, is set by how many fetch lines an iteration's path spans:
/// the front end fetches about one 64-byte line a cycle along the predicted path, and each taken jump starts a new one.
/// With the loop's address unknown, a taken jump costs a whole line and a byte 1/64 of one, so a path with fewer taken
/// jumps wins even when it is a few bytes longer. Cranelift lays out blocks in reverse postorder and puts the block
/// holding a critical edge's register moves right after the branch that takes the edge. A br_if out of a loop to a
/// block other edges also reach is such an edge, so the moves sit inline and the iteration jumps over them; as an if
/// arm, the exit and its moves are the arm's own block, which Cranelift places after the path that stays in the loop,
/// and the iteration falls through. An exit whose target can only trap is never taken on a normal run, and Cranelift
/// already places such a target out of line; it typically reads only constants for its throw helper, not the loop's
/// values, so its edge carries no moves. As an arm it would only add bytes and change the control flow the register
/// allocator sees. Likewise <c>if A else B end; T; br_if 0</c> lays out as [B][A][T]: B jumps over A to the test.
/// With the test in both arms, each arm ends in its own back edge and neither jumps forward. The block order does not
/// depend on the target, so arm64 takes the same layout; its effect there is to be measured, not assumed.
/// </para>
/// <para>
/// It runs after the last wasm-opt pass, on the module the build ships: Binaryen's remove-unused-brs turns an if
/// holding only a branch back into a br_if, and its code folding merges the copied tests back into one tail.
/// </para>
/// </remarks>
public sealed class WasmLoopBranchLayout(
    IWasmOffsetSectionGuard sections,
    IWasmFunctionSignatureReader signatures,
    IWasmLoopBodyLayout bodies,
    IWasmCodeSectionRebuilder rebuilder) : IWasmLoopBranchLayout
{
    private readonly IWasmOffsetSectionGuard _sections = sections ?? throw new ArgumentNullException(nameof(sections));
    private readonly IWasmFunctionSignatureReader _signatures = signatures ?? throw new ArgumentNullException(nameof(signatures));
    private readonly IWasmLoopBodyLayout _bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));
    private readonly IWasmCodeSectionRebuilder _rebuilder = rebuilder ?? throw new ArgumentNullException(nameof(rebuilder));

    public WasmLoopBranchLayoutResult LayOut(byte[] coreModule)
    {
        ArgumentNullException.ThrowIfNull(coreModule);
        var module = coreModule;
        var parsed = WasmMergeModule.Parse(new WasmMergeInput("core module", module));
        _sections.Check(module, parsed.CustomSections);
        var types = _signatures.Read(module, parsed.Types);
        var counts = default(WasmLoopBranchLayoutCounts);
        var laidOut = new byte[]?[parsed.Bodies.Count];
        for (var index = 0; index < laidOut.Length; index++)
        {
            var type = parsed.Functions[index];
            if (type >= (uint)types.Length)
                throw WasmMergeRead.Invalid($"function {index} names type {type}, which the module does not define");
            var result = _bodies.Lay(module, parsed.Bodies[index], types[type], types);
            counts += result.Counts;
            laidOut[index] = result.Body;
        }
        return counts.Changed == 0
            ? new(module, counts)
            : new(_rebuilder.Rebuild(module, parsed.Bodies, laidOut), counts);
    }
}
