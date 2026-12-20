// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.LoopLayouts;

namespace NetWasm.Compiler.Tests.Analysis.Arrays;

// A reference that moves at the loop's head is right when each trip runs the counter's update once, after every
// access, and entering the loop skips neither or both.
public sealed class HeadAdvanceProverTests
{
    private static readonly HeadAdvanceProver Prover = new();
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);

    // The loop runs from 1 to its backward branch at 9; its counter's update is 4 to 7; 2 is the shape's instruction.
    private static MethodBranchLayout Layout((CilOperation, CilOperand) at2) => LayoutOf(
        Op(CilOperation.Nop), Op(CilOperation.Nop), at2, Op(CilOperation.Nop), Local(CilOperation.LoadLocal, 0), Int(1),
        Op(CilOperation.Add), Local(CilOperation.StoreLocal, 0), Local(CilOperation.LoadLocal, 0), To(CilOperation.BranchIfTrue, 1),
        Op(CilOperation.Return));

    private static readonly LoopCounter Counter = new(0, 4, 7, 1);

    private static ArrayElementAccess Access(int operation) =>
        new(0, 1, 1, operation, 0, ArrayElementAccessKind.Load, Int32, (false, 1));

    public static TheoryData<string, bool> Shapes() => new()
    {
        { "entered at its head", true },
        { "entered after the update", true },
        { "entered before the update", false },
        { "an access after the update starts", false },
        { "a branch past the update", false },
        { "a branch out of the loop", true },
        { "a branch to the update", true },
    };

    [Theory]
    [MemberData(nameof(Shapes))]
    public void ShapeAdvancesAtTheHeadOrNot(string shape, bool proven)
    {
        var at2 = shape switch
        {
            "a branch past the update" => To(CilOperation.BranchIfTrue, 8),
            "a branch out of the loop" => To(CilOperation.BranchIfTrue, 10),
            "a branch to the update" => To(CilOperation.BranchIfTrue, 4),
            _ => Op(CilOperation.Nop),
        };
        var entry = shape switch
        {
            "entered after the update" => 8,
            "entered before the update" => 3,
            _ => 1,
        };
        var accesses = shape == "an access after the update starts" ? [Access(3), Access(5)] : new[] { Access(2), Access(3) };

        Assert.Equal(proven, Prover.Proves(Layout(at2), new InnermostLoop(1, 9, entry, []), Counter, [.. accesses]));
    }

    [Fact]
    public void ArgumentsAreRequired()
    {
        var layout = Layout(Op(CilOperation.Nop));
        var loop = new InnermostLoop(1, 9, 1, []);

        Assert.Throws<ArgumentNullException>(() => Prover.Proves(null!, loop, Counter, []));
        Assert.Throws<ArgumentNullException>(() => Prover.Proves(layout, null!, Counter, []));
        Assert.Throws<ArgumentNullException>(() => Prover.Proves(layout, loop, null!, []));
    }
}
