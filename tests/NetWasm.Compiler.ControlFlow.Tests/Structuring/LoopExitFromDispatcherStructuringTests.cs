// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using Xunit;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring;

using static ControlFlowTestSupport;

// An inner loop whose body is a dispatcher (two unsigned checks share one throw, as an inlined Span<T>.Slice's bounds
// checks do) and leaves both loops for the code after the outer one (ImageSharp's PngDecoderCore.DecodePixelData at O3,
// `if (read <= 0) goto end` in its read loop). The dispatcher's exit to the outer loop's exit had an empty body, which fell
// into the inner loop's continue: the method looped instead of leaving, and the edge validator failed the build.
public sealed class LoopExitFromDispatcherStructuringTests
{
    [Fact]
    public void ADispatcherExitToAnEnclosingLoopsExitLeavesEveryLoop()
    {
        var method = Structurize(Body(CliValueKind.Void, 2, [CliValueKind.I4, CliValueKind.I4],
            I(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            I(1, CilOperation.StoreLocal, new CilOperand.Index(0)),
            I(2, CilOperation.Branch, new CilOperand.BranchTarget(28)),
            // The outer loop's body: j = 0, then the inner loop's test.
            I(3, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            I(4, CilOperation.StoreLocal, new CilOperand.Index(1)),
            I(5, CilOperation.Branch, new CilOperand.BranchTarget(21)),
            // The inner loop's body: (uint)j > (uint)x or (uint)j > 100 throws.
            I(6, CilOperation.LoadLocal, new CilOperand.Index(1)),
            I(7, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(8, CilOperation.BranchIfGreaterThanUnsigned, new CilOperand.BranchTarget(12)),
            I(9, CilOperation.LoadLocal, new CilOperand.Index(1)),
            I(10, CilOperation.LoadInt32, new CilOperand.ConstantI4(100)),
            I(11, CilOperation.BranchIfLessThanOrEqualUnsigned, new CilOperand.BranchTarget(14)),
            I(12, CilOperation.LoadNull),
            I(13, CilOperation.Throw),
            // x <= 0 leaves both loops.
            I(14, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(15, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            I(16, CilOperation.BranchIfLessThanOrEqualSigned, new CilOperand.BranchTarget(31)),
            I(17, CilOperation.LoadLocal, new CilOperand.Index(1)),
            I(18, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            I(19, CilOperation.Add),
            I(20, CilOperation.StoreLocal, new CilOperand.Index(1)),
            // The inner loop's test: j < 4.
            I(21, CilOperation.LoadLocal, new CilOperand.Index(1)),
            I(22, CilOperation.LoadInt32, new CilOperand.ConstantI4(4)),
            I(23, CilOperation.BranchIfLessThanSigned, new CilOperand.BranchTarget(6)),
            I(24, CilOperation.LoadLocal, new CilOperand.Index(0)),
            I(25, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            I(26, CilOperation.Add),
            I(27, CilOperation.StoreLocal, new CilOperand.Index(0)),
            // The outer loop's test: i < 3.
            I(28, CilOperation.LoadLocal, new CilOperand.Index(0)),
            I(29, CilOperation.LoadInt32, new CilOperand.ConstantI4(3)),
            I(30, CilOperation.BranchIfLessThanSigned, new CilOperand.BranchTarget(3)),
            I(31, CilOperation.Return)));

        Assert.NotEmpty(method.Body.Regions);
    }

    // A dispatcher in a loop's exit code (the code from the loop's condition to its exit, which a break skips) whose
    // exit is the loop's exit: falling out of the dispatcher ends that code and reaches the exit, so the exit's body is
    // empty, without a label around the loop. Both the exit code and the exit go on to one return, so the exit code is
    // a dispatcher (CoreLib's Ascii.GetIndexOfFirstNonAsciiChar_Vector).
    [Fact]
    public void ADispatcherThatEndsALoopsExitCodeFallsOutToTheExit()
    {
        var method = Structurize(Body(CliValueKind.Void, 2, [CliValueKind.I4],
            I(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            I(1, CilOperation.StoreLocal, new CilOperand.Index(0)),
            I(2, CilOperation.Branch, new CilOperand.BranchTarget(10)),
            // The body: i == x breaks to the exit.
            I(3, CilOperation.LoadLocal, new CilOperand.Index(0)),
            I(4, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(5, CilOperation.BranchIfEqual, new CilOperand.BranchTarget(27)),
            I(6, CilOperation.LoadLocal, new CilOperand.Index(0)),
            I(7, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            I(8, CilOperation.Add),
            I(9, CilOperation.StoreLocal, new CilOperand.Index(0)),
            // The test: i < 8.
            I(10, CilOperation.LoadLocal, new CilOperand.Index(0)),
            I(11, CilOperation.LoadInt32, new CilOperand.ConstantI4(8)),
            I(12, CilOperation.BranchIfLessThanSigned, new CilOperand.BranchTarget(3)),
            // The exit code: x != 0 && i == 0 goes to the exit; otherwise on to the return through two more tests.
            I(13, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(14, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(19)),
            I(15, CilOperation.LoadLocal, new CilOperand.Index(0)),
            I(16, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(27)),
            I(17, CilOperation.LoadLocal, new CilOperand.Index(0)),
            I(18, CilOperation.Pop),
            I(19, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(20, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(26)),
            I(21, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(22, CilOperation.LoadInt32, new CilOperand.ConstantI4(5)),
            I(23, CilOperation.BranchIfGreaterThanSigned, new CilOperand.BranchTarget(26)),
            I(24, CilOperation.LoadLocal, new CilOperand.Index(0)),
            I(25, CilOperation.Pop),
            I(26, CilOperation.Return),
            // The exit: on to the return, through more code when x != 0.
            I(27, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(28, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(26)),
            I(29, CilOperation.LoadLocal, new CilOperand.Index(0)),
            I(30, CilOperation.Pop),
            I(31, CilOperation.Branch, new CilOperand.BranchTarget(26))));

        var regions = Descendants(method.Body).ToArray();
        var dispatcher = Assert.Single(regions.OfType<StructuredDispatcher>());
        Assert.All(dispatcher.Exits, exit => Assert.Empty(exit.Body.Regions));
        Assert.Empty(regions.OfType<StructuredLabeledBlock>());
        Assert.Empty(regions.OfType<StructuredLabelBranch>());
    }

    private static IEnumerable<StructuredRegion> Descendants(StructuredSequence sequence)
    {
        foreach (var region in sequence.Regions)
        {
            yield return region;
            IEnumerable<StructuredSequence> children = region switch
            {
                StructuredIf conditional => [conditional.WhenTrue, conditional.WhenFalse],
                StructuredLoop loop => [loop.Body, loop.ContinueBody, loop.ExitBody],
                StructuredPostTestLoop loop => [loop.Body, loop.ContinueBody, loop.ExitBody],
                StructuredLabeledBlock block => [block.Body],
                StructuredLabeledLoop loop => [loop.Body],
                StructuredDispatcher dispatcher => dispatcher.Exits.Select(exit => exit.Body),
                _ => [],
            };
            foreach (var child in children)
            {
                foreach (var descendant in Descendants(child)) yield return descendant;
            }
        }
    }
}
