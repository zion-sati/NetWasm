// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeProvidedMembers.NativeMarshalling;

// An array whose elements convert passes a native copy, made and converted by CoreLib's helpers over the element's type
// and marshaler; a null array passes null and nothing converts.
public sealed class ConvertedArrayArgumentMarshallerTests
{
    [Theory]
    [InlineData(NativeArrayElementForm.Boolean32, "bool, BoolMarshaler`1<i4>")]
    [InlineData(NativeArrayElementForm.Boolean8, "bool, BoolMarshaler`1<u1>")]
    [InlineData(NativeArrayElementForm.AnsiChar, "char, AnsiCharArrayMarshaler")]
    [InlineData(NativeArrayElementForm.Utf8String, "string, LPSTRArrayElementMarshaler")]
    [InlineData(NativeArrayElementForm.Utf16String, "string, LPWSTRMarshaler")]
    internal void AnArrayGoesInAndComesOut(NativeArrayElementForm form, string arguments)
    {
        var streams = ConvertedArrayArgumentMarshaller.Plan(1, ConversionStubs.Arrays().Resolve(CliTypeIdentity.Primitive("bool", CliValueKind.I4), form), isIn: true, isOut: true);
        string[] Unless(params string[] call) =>
            ["LoadLocal 0", "BranchIfFalse L0", .. call, "L0:"];
        string[] length = ["LoadArgument 1", "LoadArrayLength", "ConvertInt32"];

        Assert.Equal(["LoadArgument 1", $"ConvertArraySpaceToNative<{arguments}>", "StoreLocal 0",
            .. Unless(["LoadArgument 1", "LoadLocal 0", .. length, $"ConvertArrayContentsToUnmanaged<{arguments}>"])],
            ConversionStubs.Lines(streams, streams.Marshal));
        Assert.Equal(["LoadLocal 0"], ConversionStubs.Lines(streams, streams.Load));
        Assert.Equal(Unless(["LoadArgument 1", "LoadLocal 0", .. length, $"ConvertArrayContentsToManaged<{arguments}>"]),
            ConversionStubs.Lines(streams, streams.Unmarshal));
        Assert.Equal(Unless(["LoadLocal 0", .. length, $"ClearArrayNative<{arguments}>"]),
            ConversionStubs.Lines(streams, streams.Cleanup));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void AOneWayArrayIsConvertedThatWayOnly(bool isIn, bool isOut)
    {
        var streams = ConvertedArrayArgumentMarshaller.Plan(0,
            ConversionStubs.Arrays().Resolve(CliTypeIdentity.Primitive("bool", CliValueKind.I4), NativeArrayElementForm.Boolean32), isIn, isOut);

        Assert.Equal((isIn, isOut), (streams.Marshal.Length > 3, !streams.Unmarshal.IsEmpty));
        Assert.NotEmpty(streams.Cleanup);
    }
}
