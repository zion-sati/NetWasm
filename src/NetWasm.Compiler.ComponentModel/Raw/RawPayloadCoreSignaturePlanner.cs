// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ComponentModel.Raw;

/// <summary>
/// Plans the core signature of a stream or future built-in: new: () -> readable | writable &lt;&lt; 32; a stream copy:
/// (end, buffer, count) -> copy status; a future copy: (end, buffer) -> copy status; a cancel: (end) -> copy status; a
/// drop: (end) -> ().
/// </summary>
public sealed class RawPayloadCoreSignaturePlanner : IRawPayloadCoreSignaturePlanner
{
    public CanonicalAbiCoreSignature Plan(RawPayloadOperation operation)
    {
        ImmutableArray<CliValueKind> parameters = operation switch
        {
            RawPayloadOperation.StreamNew or RawPayloadOperation.FutureNew => [],
            RawPayloadOperation.StreamRead or RawPayloadOperation.StreamWrite =>
                [CliValueKind.I4, CliValueKind.ManagedAddress, CliValueKind.ManagedAddress],
            RawPayloadOperation.FutureRead or RawPayloadOperation.FutureWrite =>
                [CliValueKind.I4, CliValueKind.ManagedAddress],
            _ => [CliValueKind.I4],
        };
        var result = operation switch
        {
            RawPayloadOperation.StreamNew or RawPayloadOperation.FutureNew => CliValueKind.I8,
            RawPayloadOperation.StreamRead or RawPayloadOperation.StreamWrite
                or RawPayloadOperation.FutureRead or RawPayloadOperation.FutureWrite
                or RawPayloadOperation.StreamCancelRead or RawPayloadOperation.StreamCancelWrite => CliValueKind.I4,
            _ => CliValueKind.Void,
        };
        return new(parameters, result, parameters,
            result == CliValueKind.Void ? [] : [result], false, false);
    }
}
