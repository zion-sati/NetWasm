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

public sealed class StringArgumentPlannerTests
{
    private readonly StringArgumentPlanner _byValue = new StringArgumentPlanner(new NativeStringFormResolver(), ConversionStubs.Members());
    private readonly ByReferenceStringArgumentPlanner _byReference =
        new ByReferenceStringArgumentPlanner(new NativeStringFormResolver(), ConversionStubs.Members());
    private readonly StringBuilderArgumentPlanner _builder =
        new StringBuilderArgumentPlanner(ConversionStubs.StringBuilders(), ConversionStubs.Members());

    [Fact]
    public void AStringPassesInTheFormItsMarshalAsNames()
    {
        Assert.Contains("StringToCoTaskMemUTF8", Lines(_byValue.Plan(Argument(StringType, marshalAs: UnmanagedType.LPUTF8Str))));
        Assert.Contains("GetPinnableReference", Lines(_byValue.Plan(Argument(StringType, marshalAs: UnmanagedType.LPWStr))));
        Assert.Null(_byValue.Plan(Argument(ObjectType)));
        Rejects("", () => _byValue.Plan(Argument(StringType, marshalAs: UnmanagedType.I4)));
    }

    [Fact]
    public void AStringByReferenceIsCopiedInAndDecodedOut()
    {
        var lines = Lines(_byReference.Plan(Argument(Ref(StringType), marshalAs: UnmanagedType.LPUTF8Str)));

        Assert.Contains("StringToCoTaskMemUTF8", lines);
        Assert.Contains("PtrToStringUTF8", lines);
        Assert.DoesNotContain("PtrToStringUTF8",
            Lines(_byReference.Plan(Argument(Ref(StringType), NativeParameterFlow.In, UnmanagedType.LPUTF8Str))));
        Assert.Null(_byReference.Plan(Argument(StringType)));
        Assert.Null(_byReference.Plan(Argument(Ref(ObjectType))));
        Rejects("", () => _byReference.Plan(Argument(Ref(StringType), marshalAs: UnmanagedType.I4)));
    }

    [Fact]
    public void AStringBuilderComesBackWithoutAttributes()
    {
        Assert.False(_builder.Plan(Argument(BuilderType))!.Unmarshal.IsEmpty);
        Assert.True(_builder.Plan(Argument(BuilderType, NativeParameterFlow.In))!.Unmarshal.IsEmpty);
        Assert.Null(_builder.Plan(Argument(StringType)));
        Rejects("", () => _builder.Plan(Argument(BuilderType, marshalAs: UnmanagedType.I4)));
    }
}
