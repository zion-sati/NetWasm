// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeProvidedMembers.NativeMarshalling;

// A StringBuilder passes a native buffer of its capacity, which holds its text only when it goes in and is read back
// only when it comes out, by the conversion of its encoding.
public sealed class StringBuilderArgumentMarshallerTests
{
    [Theory]
    [InlineData(NativeStringBuilderForm.Ansi, "ConvertToNativeUtf8", "ConvertToManagedAnsi")]
    [InlineData(NativeStringBuilderForm.Utf8, "ConvertToNativeUtf8", "ConvertToManagedUtf8")]
    [InlineData(NativeStringBuilderForm.Utf16, "ConvertToNativeUni", "ConvertToManagedUni")]
    internal void ABuilderGoesInAndComesOut(NativeStringBuilderForm form, string toNative, string toManaged)
    {
        var streams = StringBuilderArgumentMarshaller.Plan(2, ConversionStubs.StringBuilders().Resolve(form), isIn: true, isOut: true,
            ConversionStubs.Members());

        Assert.Equal(["LoadArgument 2", "LoadInt32 1", toNative, "StoreLocal 0"], ConversionStubs.Lines(streams, streams.Marshal));
        Assert.Equal(["LoadLocal 0"], ConversionStubs.Lines(streams, streams.Load));
        Assert.Equal(["LoadArgument 2", "LoadLocal 0", toManaged], ConversionStubs.Lines(streams, streams.Unmarshal));
        Assert.Equal(["LoadLocal 0", "FreeCoTaskMem"], ConversionStubs.Lines(streams, streams.Cleanup));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void AOneWayBuilderStillHasItsBuffer(bool isIn, bool isOut)
    {
        var streams = StringBuilderArgumentMarshaller.Plan(0,
            ConversionStubs.StringBuilders().Resolve(NativeStringBuilderForm.Utf16), isIn, isOut, ConversionStubs.Members());

        Assert.Equal(["LoadArgument 0", $"LoadInt32 {(isIn ? 1 : 0)}", "ConvertToNativeUni", "StoreLocal 0"],
            ConversionStubs.Lines(streams, streams.Marshal));
        Assert.Equal(isOut, !streams.Unmarshal.IsEmpty);
    }
}
