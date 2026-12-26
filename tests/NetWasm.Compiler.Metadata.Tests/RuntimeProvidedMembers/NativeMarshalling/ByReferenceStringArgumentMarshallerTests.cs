// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeProvidedMembers.NativeMarshalling;

// A string by reference passes a pointer's address: the caller's string goes in as a native copy, the string the pointer
// names after the call comes out, and that memory is freed whichever way it went.
public sealed class ByReferenceStringArgumentMarshallerTests
{
    [Theory]
    [InlineData(NativeStringForm.Utf8, "StringToCoTaskMemUTF8", "PtrToStringUTF8")]
    [InlineData(NativeStringForm.Utf16, "StringToCoTaskMemUni", "PtrToStringUni")]
    internal void AStringGoesInAndComesOut(NativeStringForm form, string toNative, string toManaged)
    {
        var streams = ByReferenceStringArgumentMarshaller.Plan(1, form, isIn: true, isOut: true, ConversionStubs.Members());

        Assert.Equal(["LoadArgument 1", "LoadObject primitive:string", toNative, "StoreLocal 0"],
            ConversionStubs.Lines(streams, streams.Marshal));
        Assert.Equal(["LoadLocalAddress 0"], ConversionStubs.Lines(streams, streams.Load));
        Assert.Equal(["LoadArgument 1", "LoadLocal 0", toManaged, "StoreObject primitive:string"],
            ConversionStubs.Lines(streams, streams.Unmarshal));
        Assert.Equal(["LoadLocal 0", "FreeCoTaskMem"], ConversionStubs.Lines(streams, streams.Cleanup));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void AOneWayStringIsConvertedThatWayOnly(bool isIn, bool isOut)
    {
        var streams = ByReferenceStringArgumentMarshaller.Plan(0, NativeStringForm.Utf8, isIn, isOut, ConversionStubs.Members());

        Assert.Equal((isIn, isOut), (!streams.Marshal.IsEmpty, !streams.Unmarshal.IsEmpty));
        Assert.Equal(["LoadLocal 0", "FreeCoTaskMem"], ConversionStubs.Lines(streams, streams.Cleanup));
    }
}
