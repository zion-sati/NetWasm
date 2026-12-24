// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ComponentModel.Raw;

/// <summary>
/// Plans a stream or future built-in: its fixed core signature and the payload type an
/// adapter copies elements of.
/// </summary>
public sealed class RawPayloadImportLayoutBuilder(
    IWitCanonicalTypeResolver types,
    IRawPayloadImportNamer names,
    IRawPayloadCoreSignaturePlanner signatures) : IRawWitImportLayoutBuilder
{
    private readonly IWitCanonicalTypeResolver _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IRawPayloadImportNamer _names = names ?? throw new ArgumentNullException(nameof(names));
    private readonly IRawPayloadCoreSignaturePlanner _signatures =
        signatures ?? throw new ArgumentNullException(nameof(signatures));

    public RawWitImportLayout Build(RawWitImportLayoutRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.Declaration is not RawWitImportDeclaration.Payload payload)
        {
            throw ComponentException.Invalid("payload layout builder requires a payload declaration");
        }
        var type = _types.Resolve(request.Document, new WitTypeReference.Defined(payload.TypeId));
        var stream = type.Kind == CanonicalAbiTypeKind.Stream;
        if (!stream && type.Kind != CanonicalAbiTypeKind.Future
            || IsStreamOperation(payload.Operation) != stream)
        {
            throw ComponentException.Invalid("raw payload built-in does not match its stream or future type");
        }
        var identity = new RawCanonicalImportIdentity(
            payload.InterfaceName.Length == 0 ? "$root" : payload.InterfaceName,
            _names.Name(payload));
        return new RawWitImportLayout.Payload(
            request.Target,
            identity,
            _signatures.Plan(payload.Operation),
            payload,
            type);
    }

    private static bool IsStreamOperation(RawPayloadOperation operation) => operation is
        RawPayloadOperation.StreamNew or RawPayloadOperation.StreamRead or RawPayloadOperation.StreamWrite
        or RawPayloadOperation.StreamCancelRead or RawPayloadOperation.StreamCancelWrite
        or RawPayloadOperation.StreamDropReadable or RawPayloadOperation.StreamDropWritable;
}
