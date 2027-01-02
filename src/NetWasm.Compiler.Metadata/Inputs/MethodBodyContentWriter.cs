// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers;
using System.Buffers.Binary;
using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata.Inputs;

internal sealed class MethodBodyContentWriter : IMethodBodyContentWriter
{
    private readonly ISignatureContentWriter _signatures;
    private readonly IIlContentWriter _il;

    public MethodBodyContentWriter(ISignatureContentWriter signatures, IIlContentWriter il)
    {
        _signatures = signatures ?? throw new ArgumentNullException(nameof(signatures));
        _il = il ?? throw new ArgumentNullException(nameof(il));
    }

    public void Write(IBufferWriter<byte> content, MetadataReader reader, MethodBodyBlock body, IEntityFingerprinter entities)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(entities);
        Int(content, body.MaxStack);
        Int(content, body.LocalVariablesInitialized ? 1 : 0);
        Int(content, body.LocalSignature.IsNil ? 0 : 1);
        if (!body.LocalSignature.IsNil)
            _signatures.Write(content, SignatureForm.Member, reader.GetBlobReader(reader.GetStandaloneSignature(body.LocalSignature).Signature), entities);
        Int(content, body.ExceptionRegions.Length);
        foreach (var region in body.ExceptionRegions)
        {
            Int(content, (int)region.Kind);
            Int(content, region.TryOffset);
            Int(content, region.TryLength);
            Int(content, region.HandlerOffset);
            Int(content, region.HandlerLength);
            BinaryPrimitives.WriteUInt128LittleEndian(content.GetSpan(16), entities.Fingerprint(region.CatchType));
            content.Advance(16);
            Int(content, region.FilterOffset);
        }
        var il = body.GetILBytes()!;
        Int(content, il.Length);
        _il.Write(content, reader, il, entities);
    }

    private static void Int(IBufferWriter<byte> content, int value)
    {
        BinaryPrimitives.WriteInt32LittleEndian(content.GetSpan(4), value);
        content.Advance(4);
    }
}
