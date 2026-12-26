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

public sealed class ScalarArgumentPlannerTests
{
    private readonly ScalarArgumentPlanner _byValue = new ScalarArgumentPlanner(new NativeScalarFormResolver(), ConversionStubs.Members());
    private readonly ByReferenceScalarArgumentPlanner _byReference =
        new ByReferenceScalarArgumentPlanner(new NativeScalarFormResolver(), ConversionStubs.Members());

    [Fact]
    public void ABoolConverts()
    {
        Assert.NotEqual(["call", "LoadArgument 0", "after", "finally"], Lines(_byValue.Plan(Argument(BoolType))));
        Assert.Null(_byValue.Plan(Argument(Int32Type)));
        Assert.Null(_byValue.Plan(Argument(Ref(BoolType))));
    }

    [Fact]
    public void ABoolByReferenceGoesThroughANativeLocal()
    {
        Assert.Contains("LoadLocalAddress 0", Lines(_byReference.Plan(Argument(Ref(BoolType)))));
        Assert.Null(_byReference.Plan(Argument(Ref(Int32Type))));
        Assert.Null(_byReference.Plan(Argument(BoolType)));
    }

    [Theory]
    [InlineData(NativeParameterFlow.In, false)]
    [InlineData(NativeParameterFlow.Out, true)]
    public void OnlyAnOutArgumentConvertsBack(object flow, bool back) =>
        Assert.Equal(back, !_byReference.Plan(Argument(Ref(BoolType), (NativeParameterFlow)flow))!.Unmarshal.IsEmpty);

    [Fact]
    public void AMarshalAsOfAnotherTypeFailsTheBuild()
    {
        Rejects("", () => _byValue.Plan(Argument(BoolType, marshalAs: UnmanagedType.LPStr)));
        Rejects("", () => _byReference.Plan(Argument(Ref(BoolType), marshalAs: UnmanagedType.LPStr)));
    }
}
