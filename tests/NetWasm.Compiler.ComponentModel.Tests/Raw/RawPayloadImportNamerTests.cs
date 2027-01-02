// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Raw;

namespace NetWasm.Compiler.ComponentModel.Tests.Raw;

public sealed class RawPayloadImportNamerTests
{
    private static readonly WitFunction Send = new("send", [], null, new("freestanding"));

    [Theory]
    [InlineData(RawPayloadOperation.StreamNew, 0, "[stream-new-0]send")]
    [InlineData(RawPayloadOperation.StreamRead, 0, "[async-lower][stream-read-0]send")]
    [InlineData(RawPayloadOperation.StreamWrite, 0, "[async-lower][stream-write-0]send")]
    [InlineData(RawPayloadOperation.StreamCancelRead, 0, "[stream-cancel-read-0]send")]
    [InlineData(RawPayloadOperation.StreamCancelWrite, 0, "[stream-cancel-write-0]send")]
    [InlineData(RawPayloadOperation.StreamDropReadable, 0, "[stream-drop-readable-0]send")]
    [InlineData(RawPayloadOperation.StreamDropWritable, 0, "[stream-drop-writable-0]send")]
    [InlineData(RawPayloadOperation.FutureNew, 1, "[future-new-1]send")]
    [InlineData(RawPayloadOperation.FutureRead, 1, "[async-lower][future-read-1]send")]
    [InlineData(RawPayloadOperation.FutureWrite, 1, "[async-lower][future-write-1]send")]
    [InlineData(RawPayloadOperation.FutureDropReadable, 1, "[future-drop-readable-1]send")]
    [InlineData(RawPayloadOperation.FutureDropWritable, 1, "[future-drop-writable-1]send")]
    public void NamesEachBuiltInByItsOperationItsIndexAndItsFunction(RawPayloadOperation operation, int index, string name)
    {
        var payload = new RawWitImportDeclaration.Payload("sample:io/api@0.3.2", "sample:io/api@0.3.2", Send, index, index, operation);

        Assert.Equal(name, new RawPayloadImportNamer().Name(payload));
    }

    // The index is the payload's position in the function, not its type: two payloads of one function differ by it.
    [Fact]
    public void TheIndexAndTheFunctionNameComeFromTheDeclaration()
    {
        var other = new WitFunction("receive", [], null, new("freestanding"));
        var payload = new RawWitImportDeclaration.Payload("", "", other, 7, 0, RawPayloadOperation.FutureRead);

        Assert.Equal("[async-lower][future-read-7]receive", new RawPayloadImportNamer().Name(payload));
    }
}
