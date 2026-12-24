// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.StateMachines.StateMachineFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync;

public sealed class StateMachineShapesTests
{
    [Fact]
    public void ThisIsArgumentZero()
    {
        Assert.True(StateMachineShapes.IsThis(new(0, 1, CilOperation.LoadArgument, Slot(0))));
        Assert.False(StateMachineShapes.IsThis(new(0, 1, CilOperation.LoadArgument, Slot(1))));
        Assert.False(StateMachineShapes.IsThis(new(0, 1, CilOperation.LoadLocal, Slot(0))));
    }

    [Theory]
    [InlineData("AsyncTaskMethodBuilder", "Start", true)]
    [InlineData("AsyncIteratorMethodBuilder", "Start", true)]
    [InlineData("AsyncTaskMethodBuilder", "Create", false)]
    [InlineData("AsyncVoidMethodBuilder", "Start", false)]
    public void ABuilderCallIsACallOfABuildersMethodOfTheName(string builder, string called, bool matches)
    {
        var target = Calls(called, Struct(builder, "System.Runtime.CompilerServices"));

        Assert.Equal(matches, StateMachineShapes.IsBuilderCall(new(0, 5, CilOperation.Call, target), "Start"));
        Assert.False(StateMachineShapes.IsBuilderCall(new(0, 5, CilOperation.CallVirtual, target), "Start"));
        Assert.False(StateMachineShapes.IsBuilderCall(new(0, 5, CilOperation.Call, None), "Start"));
    }
}
