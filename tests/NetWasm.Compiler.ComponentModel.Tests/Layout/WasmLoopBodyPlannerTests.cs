// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Layout;
using NetWasm.Compiler.ComponentModel.Merging;
using static NetWasm.Compiler.ComponentModel.Tests.Layout.LoopLayoutModules;

namespace NetWasm.Compiler.ComponentModel.Tests.Layout;

public sealed class WasmLoopBodyPlannerTests
{
    private static readonly WasmFunctionSignature NoValues = new([], []);
    private readonly WasmLoopBodyPlanner _planner = new();

    [Fact]
    public void PlansAnExitAtItsBranch()
    {
        // block; loop; br_if 1; end; end; end
        byte[] body = [Block, Empty, Loop, Empty, 0x20, 0x00, BrIf, 0x01, End, End, End];
        WasmBodyInstruction[] instructions =
            [new(0, 2, Block), new(2, 4, Loop), new(4, 6, 0x20), new(6, 8, BrIf), new(8, 9, End), new(9, 10, End), new(10, 11, End)];

        var plan = _planner.Plan(body, instructions, NoValues, [NoValues]);

        var (offset, exit) = Assert.Single(plan.Exits);
        Assert.Equal((6, 1u), (offset, exit.Label));
        Assert.Empty(exit.Carried);
        Assert.Empty(plan.Insertions);
        Assert.Empty(plan.Removals);
        Assert.Equal(new WasmLoopBranchLayoutCounts(Exits: 1), plan.Counts);
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        Assert.Throws<ArgumentNullException>(() => _planner.Plan(null!, [], NoValues, []));
        Assert.Throws<ArgumentNullException>(() => _planner.Plan([], null!, NoValues, []));
        Assert.Throws<ArgumentNullException>(() => _planner.Plan([], [], null!, []));
        Assert.Throws<ArgumentNullException>(() => _planner.Plan([], [], NoValues, null!));
    }
}
