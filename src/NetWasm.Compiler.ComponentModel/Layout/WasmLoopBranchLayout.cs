// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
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
public sealed class WasmLoopBranchLayout : IWasmLoopBranchLayout
{
    private const byte CodeSection = 10;

    public WasmLoopBranchLayoutResult LayOut(byte[] coreModule)
    {
        ArgumentNullException.ThrowIfNull(coreModule);
        var module = coreModule;
        var parsed = WasmMergeModule.Parse(new WasmMergeInput("core module", module));
        foreach (var section in parsed.CustomSections)
        {
            var at = section.Start;
            var name = WasmMergeRead.Name(module, ref at);
            if (name.StartsWith(".debug_", StringComparison.Ordinal) ||
                name.StartsWith("metadata.code.", StringComparison.Ordinal) || name == "sourceMappingURL")
            {
                throw WasmMergeRead.Invalid(
                    $"a core module holds the '{name}' section, whose code offsets the loop layout would move");
            }
        }
        var types = new WasmFunctionSignature[parsed.Types.Count];
        for (var index = 0; index < types.Length; index++) types[index] = Signature(module, parsed.Types[index]);
        var counts = default(WasmLoopBranchLayoutCounts);
        var bodies = new byte[]?[parsed.Bodies.Count];
        for (var index = 0; index < bodies.Length; index++)
        {
            var type = parsed.Functions[index];
            if (type >= (uint)types.Length)
                throw WasmMergeRead.Invalid($"function {index} names type {type}, which the module does not define");
            bodies[index] = Body(module, parsed.Bodies[index], types[type], types, ref counts);
        }
        return counts.Changed == 0
            ? new(module, counts)
            : new(Rebuild(module, parsed.Bodies, bodies), counts);
    }

    // The body laid out, or null when its plan changes nothing.
    private static byte[]? Body(
        byte[] module,
        WasmMergeRange body,
        WasmFunctionSignature signature,
        IReadOnlyList<WasmFunctionSignature> types,
        ref WasmLoopBranchLayoutCounts counts)
    {
        var instructions = new List<WasmBodyInstruction>();
        var end = body.Start + body.Length;
        var last = -1;
        var lastOpcode = (byte)0;
        WasmExpressionRemapper.Walk(module, body.Start, body.Length, (offset, opcode) =>
        {
            if (last >= 0) instructions.Add(new(last, offset, lastOpcode));
            (last, lastOpcode) = (offset, opcode);
        });
        if (last >= 0) instructions.Add(new(last, end, lastOpcode));
        var plan = WasmLoopBodyPlanner.Plan(module, instructions, signature, types);
        counts += plan.Counts;
        return plan.Counts.Changed == 0 ? null : WasmLoopBodyWriter.Write(module, body, instructions, signature, plan);
    }

    private static WasmFunctionSignature Signature(byte[] module, WasmMergeRange type)
    {
        var at = type.Start + 1;
        var parameters = ValueTypes(module, ref at);
        var results = ValueTypes(module, ref at);
        return new(parameters, results);
    }

    private static WasmValueType[] ValueTypes(byte[] module, ref int at)
    {
        var types = new WasmValueType[WasmMergeRead.Unsigned(module, ref at)];
        for (var index = 0; index < types.Length; index++) types[index] = WasmValueType.Read(module, ref at);
        return types;
    }

    // The module with its code section rewritten from the bodies, each laid out one or the original; every other
    // section is copied as it is.
    private static byte[] Rebuild(byte[] module, List<WasmMergeRange> original, byte[]?[] bodies)
    {
        var code = new WasmMergeSink(module.Length);
        code.Unsigned((uint)bodies.Length);
        for (var index = 0; index < bodies.Length; index++)
        {
            ReadOnlySpan<byte> body = bodies[index] is { } laidOut
                ? laidOut
                : module.AsSpan(original[index].Start, original[index].Length);
            code.Unsigned((uint)body.Length);
            code.Write(body);
        }
        var output = new WasmMergeSink(module.Length + code.Length);
        output.Write(module.AsSpan(0, WasmBinaryFormat.Header.Length));
        var at = WasmBinaryFormat.Header.Length;
        while (at < module.Length)
        {
            var start = at;
            var id = WasmMergeRead.Byte(module, ref at);
            var size = WasmMergeRead.Unsigned(module, ref at);
            WasmMergeRead.Bytes(module, ref at, size);
            if (id == CodeSection) output.Section(CodeSection, code);
            else output.Write(module.AsSpan(start, at - start));
        }
        return output.ToArray();
    }
}
