// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.NativeStructs;
using static NetWasm.Compiler.Metadata.Tests.NativeStructs.NativeFieldFixtures;

namespace NetWasm.Compiler.Metadata.Tests.NativeStructs;

public sealed class NativeStructLayoutPlannerTests
{
    [Fact]
    public void AStubsPassIsNoStructure()
    {
        var types = new Types(Layout(4, 4), pass => Assert.Equal((8, false), (pass.PointerSize, pass.Structure)));

        Assert.Equal(4, new NativeStructLayoutPlanner(types).Plan(I4, 8)!.Size);
        Assert.Throws<ArgumentNullException>("type", () => new NativeStructLayoutPlanner(types).Plan(null!, 8));
    }

    // Why a plan failed counts only when it did.
    [Theory]
    [InlineData(true, false, false)]
    [InlineData(false, true, true)]
    public void AStructuresPlanSaysWhyItFailed(bool planned, bool rejected, bool invalid)
    {
        var types = new Types(planned ? Layout(4, 4) : null, pass =>
        {
            Assert.Equal((8, true), (pass.PointerSize, pass.Structure));
            pass.Rejected = pass.InvalidBase = true;
        });

        var plan = new NativeStructurePlanner(types).Plan(I4, 8);

        Assert.Equal((planned, rejected, invalid), (plan.Layout is not null, plan.Rejected, plan.InvalidBase));
        Assert.Throws<ArgumentNullException>("type", () => new NativeStructurePlanner(types).Plan(null!, 8));
    }

    private sealed class Types(NativeStructLayout? layout, Action<NativeStructPass> seen) : INativeStructTypePlanner
    {
        public NativeStructLayout? Plan(CliTypeIdentity type, NativeStructPass pass)
        {
            seen(pass);
            return layout;
        }
    }
}
