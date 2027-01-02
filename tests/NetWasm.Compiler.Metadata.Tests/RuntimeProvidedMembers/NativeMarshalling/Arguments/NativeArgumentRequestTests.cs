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

public sealed class NativeArgumentRequestTests
{
    // Without [In] or [Out] a value goes in, and a by-reference one also comes back.
    [Theory]
    [InlineData(NativeParameterFlow.None, true, true, false)]
    [InlineData(NativeParameterFlow.In, true, false, false)]
    [InlineData(NativeParameterFlow.Out, false, true, true)]
    [InlineData(NativeParameterFlow.In | NativeParameterFlow.Out, true, true, true)]
    public void TheAttributesSayWhichWayAnArgumentGoes(object flow, bool goesIn, bool comesBack, bool isOut)
    {
        var request = Argument(Int32Type, (NativeParameterFlow)flow);

        Assert.Equal((goesIn, comesBack, isOut), (request.GoesIn, request.ComesBack, request.IsOut));
    }

    [Fact]
    public void OnlyAByReferenceArgumentHasAReferent()
    {
        Assert.Equal(Int32Type, Argument(Ref(Int32Type)).Referent);
        Assert.Null(Argument(Int32Type).Referent);
    }
}
