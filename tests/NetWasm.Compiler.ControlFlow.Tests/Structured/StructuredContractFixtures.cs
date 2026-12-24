// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using New = NetWasm.Compiler.ControlFlow.Structured;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;

namespace NetWasm.Compiler.ControlFlow.Tests.Structured;

// What the structured contract tests share: a one-block method, the index of some source instructions and the
// contract validator composed of its real actors.
internal static class StructuredContractFixtures
{
    // One block starting at offset 0, of the single instruction ret.
    public static New.StructuredMethod Method() => Structurize(Body(CliValueKind.Void, 0, [], I(0, CilOperation.Return)));

    public static New.StructuredSourceIndex Index(params CilInstruction[] source) =>
        new New.StructuredSourceIndexer().Index([.. source]);

    public static New.StructuredInstructionContractValidator Validator()
    {
        var finder = new New.StructuredSourceInstructionFinder();
        var instructions = new New.StructuredSourceInstructionMatcher(finder);
        return new(
            new New.StructuredSourceIndexer(),
            instructions,
            new New.StructuredExitMatcher(finder, instructions, new New.StructuredBranchTargetMatcher()),
            new New.StructuredBlockRangeMatcher());
    }
}
