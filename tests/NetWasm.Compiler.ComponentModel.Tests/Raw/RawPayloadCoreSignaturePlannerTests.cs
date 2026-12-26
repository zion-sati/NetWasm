// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Raw;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ComponentModel.Tests.Raw;

public sealed class RawPayloadCoreSignaturePlannerTests
{
    [Theory]
    [InlineData(RawPayloadOperation.StreamNew, "", "I8")]
    [InlineData(RawPayloadOperation.StreamRead, "I4,ManagedAddress,ManagedAddress", "I4")]
    [InlineData(RawPayloadOperation.StreamWrite, "I4,ManagedAddress,ManagedAddress", "I4")]
    [InlineData(RawPayloadOperation.StreamCancelRead, "I4", "I4")]
    [InlineData(RawPayloadOperation.StreamCancelWrite, "I4", "I4")]
    [InlineData(RawPayloadOperation.StreamDropReadable, "I4", "Void")]
    [InlineData(RawPayloadOperation.StreamDropWritable, "I4", "Void")]
    [InlineData(RawPayloadOperation.FutureNew, "", "I8")]
    [InlineData(RawPayloadOperation.FutureRead, "I4,ManagedAddress", "I4")]
    [InlineData(RawPayloadOperation.FutureWrite, "I4,ManagedAddress", "I4")]
    [InlineData(RawPayloadOperation.FutureDropReadable, "I4", "Void")]
    [InlineData(RawPayloadOperation.FutureDropWritable, "I4", "Void")]
    public void PlansEachBuiltInsFixedCoreSignature(RawPayloadOperation operation, string parameters, string result)
    {
        var signature = new RawPayloadCoreSignaturePlanner().Plan(operation);

        Assert.Equal(parameters, string.Join(",", signature.Parameters));
        Assert.Equal(parameters, string.Join(",", signature.FlatParameters));
        Assert.Equal(Enum.Parse<CliValueKind>(result), signature.Result);
        Assert.Equal(result == "Void" ? "" : result, string.Join(",", signature.FlatResults));
        Assert.False(signature.IndirectParameters || signature.IndirectResult);
    }
}
