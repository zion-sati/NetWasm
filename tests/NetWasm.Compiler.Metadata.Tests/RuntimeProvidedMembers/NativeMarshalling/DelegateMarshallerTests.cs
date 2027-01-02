// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeProvidedMembers.NativeMarshalling;

// Delegates pass as the pointers Marshal's conversions give, null as a null pointer.
public sealed class DelegateMarshallerTests
{
    private static readonly CliTypeIdentity Callee = CliTypeIdentity.Named(new("Program"), "", "Callee", false);

    [Fact]
    public void AnArgumentIsAPointerAndStaysAliveUntilTheCallReturns()
    {
        var streams = DelegateArgumentMarshaller.Plan(2, Callee, ConversionStubs.Members());

        Assert.Equal(["LoadInt32 0", "ConvertNativeInt", "StoreLocal 0", "LoadArgument 2", "BranchIfFalse L0", "LoadArgument 2",
            "GetFunctionPointerForDelegate<Callee>", "StoreLocal 0", "L0:"], ConversionStubs.Lines(streams, streams.Marshal));
        Assert.Equal(["LoadLocal 0"], ConversionStubs.Lines(streams, streams.Load));
        Assert.Equal(["LoadArgument 2", "KeepAlive"], ConversionStubs.Lines(streams, streams.Unmarshal));
        Assert.Empty(streams.Cleanup);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void AnArgumentByReferenceGoesTheWaysItIsTold(bool isIn, bool isOut)
    {
        var streams = DelegateArgumentMarshaller.PlanByReference(1, Callee, isIn, isOut, ConversionStubs.Members());

        var before = ConversionStubs.Lines(streams, streams.Marshal);
        var after = ConversionStubs.Lines(streams, streams.Unmarshal);
        Assert.Equal(isIn, before.Contains("GetFunctionPointerForDelegate<Callee>"));
        Assert.Equal(["LoadLocalAddress 0"], ConversionStubs.Lines(streams, streams.Load));
        Assert.Equal([
            .. isOut
                ? (string[])[isIn ? "LoadLocal 1" : "LoadNull", "StoreLocal 2", "LoadLocal 0", "BranchIfFalse L0", "LoadLocal 0", "GetDelegateForFunctionPointer<Callee>",
                    "StoreLocal 2", "L0:", "LoadArgument 1", "LoadLocal 2", "StoreObject " + Callee.CanonicalName]
                : [],
            .. isIn ? (string[])["LoadLocal 1", "KeepAlive"] : []], after);
    }

    [Fact]
    public void AResultIsTheDelegateOfThePointer()
    {
        var streams = DelegateResultMarshaller.Plan(Callee, ConversionStubs.Members());

        Assert.Equal(["StoreLocal 0", "LoadNull", "StoreLocal 1", "LoadLocal 0", "BranchIfFalse L0", "LoadLocal 0",
            "GetDelegateForFunctionPointer<Callee>", "StoreLocal 1", "L0:"], ConversionStubs.Lines(streams, streams.Store));
        Assert.Equal(["LoadLocal 1"], ConversionStubs.Lines(streams, streams.Load));
    }
}
