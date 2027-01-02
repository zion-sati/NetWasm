// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ValueSets.BodyWalks;
using NetWasm.Compiler.Analysis.ValueSets;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.ValueSets.ValueFlowFixtures;

namespace NetWasm.Compiler.Tests.Analysis.ValueSets.BodyWalks;

public sealed class TrackedVariablesFactoryTests
{
    [Fact]
    public void FollowsWhatHasAFollowedTypeAndNoAddressTaken()
    {
        var variables = new TrackedVariablesFactory(Types(), new ArgumentTypeReader(), TrackedVariables.Allowance).Create(Body(
            Method(9, "Uses", Program, true, NoResult, Kind, Int, Small), [Kind, Kind, Int],
            At(CilOperation.LoadLocalAddress, 1), Op(CilOperation.Pop), At(CilOperation.LoadArgumentAddress, 2), Op(CilOperation.Pop), Op(CilOperation.Return)));
        Assert.Equal(Kind, variables.TypeOf(TrackedVariable.Local(0)));
        Assert.Null(variables.TypeOf(TrackedVariable.Local(1)));
        Assert.Null(variables.TypeOf(TrackedVariable.Local(2)));
        Assert.Equal(Kind, variables.TypeOf(TrackedVariable.Argument(0)));
        Assert.Null(variables.TypeOf(TrackedVariable.Argument(1)));
        Assert.Null(variables.TypeOf(TrackedVariable.Argument(2)));
    }
}
