// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Runtime.InteropServices;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.NativeInterop;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling.Arguments;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling.Results;
using static NetWasm.Compiler.Metadata.Tests.RuntimeProvidedMembers.NativeMarshalling.SignatureTypes;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeProvidedMembers.NativeMarshalling.Arguments;

public sealed class HandleArgumentPlannerTests
{
    private static HandleArgumentPlanner ByValue(HandleKind? kind) => new HandleArgumentPlanner(new Handles(kind), ConversionStubs.Members());

    [Fact]
    public void AHandlePassesByItsFamilysRules()
    {
        Assert.Contains("SafeHandleAddRef", Lines(ByValue(HandleKind.Safe).Plan(Argument(HandleType))));
        Assert.Equal(["call", "LoadArgument 0", "LoadField", "after", "LoadArgument 0", "KeepAlive", "finally"],
            Lines(ByValue(HandleKind.Critical).Plan(Argument(HandleType))));
        Assert.Null(ByValue(HandleKind.Safe).Plan(Argument(PairType)));
        Rejects("A native parameter of a reference type must be", () => ByValue(null).Plan(Argument(HandleType)));
    }

    [Theory]
    [InlineData(NativeParameterFlow.In, false)]
    [InlineData(NativeParameterFlow.Out, true)]
    [InlineData(NativeParameterFlow.None, true)]
    public void AHandleByReferenceIsMadeOnlyWhenOneComesBack(object flow, bool made)
    {
        var handles = new Handles(HandleKind.Safe);
        var planner = new ByReferenceHandleArgumentPlanner(handles, handles, ConversionStubs.Members());

        Assert.NotNull(planner.Plan(Argument(Ref(HandleType), (NativeParameterFlow)flow)));

        Assert.Equal(made ? ["out"] : [], handles.Positions);
    }

    [Fact]
    public void AnotherReferenceTypeByReferenceFailsTheBuild()
    {
        var handles = new Handles(null);
        var planner = new ByReferenceHandleArgumentPlanner(handles, handles, ConversionStubs.Members());

        Rejects("A by-reference native parameter of a reference type must be", () => planner.Plan(Argument(Ref(ObjectType))));
        Assert.Null(planner.Plan(Argument(Ref(Int32Type))));
        Assert.Null(planner.Plan(Argument(HandleType)));
    }

    [Fact]
    public void AHandleRefPassesItsHandle()
    {
        var planner = new HandleRefArgumentPlanner(ConversionStubs.Members());

        Assert.Contains("get_Handle", Lines(planner.Plan(Argument(HandleRefType))));
        Assert.Null(planner.Plan(Argument(PairType)));
    }
}
