// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Raw;

/// <summary>
/// Names a stream or future built-in as the component model does: the operation and the type's index, then the
/// function's name, with a prefix for the operations that lower asynchronously.
/// </summary>
public sealed class RawPayloadImportNamer : IRawPayloadImportNamer
{
    public string Name(RawWitImportDeclaration.Payload payload)
    {
        var (operation, asynchronous) = payload.Operation switch
        {
            RawPayloadOperation.StreamNew => ("stream-new", false),
            RawPayloadOperation.StreamRead => ("stream-read", true),
            RawPayloadOperation.StreamWrite => ("stream-write", true),
            RawPayloadOperation.StreamCancelRead => ("stream-cancel-read", false),
            RawPayloadOperation.StreamCancelWrite => ("stream-cancel-write", false),
            RawPayloadOperation.StreamDropReadable => ("stream-drop-readable", false),
            RawPayloadOperation.StreamDropWritable => ("stream-drop-writable", false),
            RawPayloadOperation.FutureNew => ("future-new", false),
            RawPayloadOperation.FutureRead => ("future-read", true),
            RawPayloadOperation.FutureWrite => ("future-write", true),
            RawPayloadOperation.FutureDropReadable => ("future-drop-readable", false),
            _ => ("future-drop-writable", false),
        };
        return $"{(asynchronous ? "[async-lower]" : "")}[{operation}-{payload.Index}]{payload.Function.Name}";
    }
}
