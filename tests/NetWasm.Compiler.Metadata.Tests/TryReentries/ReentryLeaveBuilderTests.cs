// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.TryReentries;
using static NetWasm.Compiler.Metadata.Tests.TryReentries.TryReentryFixtures;

namespace NetWasm.Compiler.Metadata.Tests.TryReentries;

public sealed class ReentryLeaveBuilderTests
{
    [Fact]
    public void StoresTheTargetsNumberAndLeavesToTheEntryPoint()
    {
        var plan = ReenteringPlan() with { Targets = new Dictionary<ExceptionZone, int[]> { [Reentered] = [1, 2] } };

        Assert.Equal(
        [
            new(CilOperation.LoadInt32, new CilOperand.ConstantI4(2)),
            new(CilOperation.StoreLocal, new CilOperand.Index(3)),
            new LoweredInstruction(CilOperation.Leave, new CilOperand.BranchTarget(1)),
        ], new ReentryLeaveBuilder().Build(new(Reentered, 2), plan, ReenteringPlacement()));
    }
}
