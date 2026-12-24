// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Diagnostics.CodeAnalysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.CalleeFacts;

// A body that cannot be read counts too: an edit may make it one that can.
internal sealed class RecordingCalleeMethodBodyReader(ICalleeMethodBodyReader inner, IEvaluatedMethodLedger ledger) : ICalleeMethodBodyReader
{
    private readonly ICalleeMethodBodyReader _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    private readonly IEvaluatedMethodLedger _ledger = ledger ?? throw new ArgumentNullException(nameof(ledger));

    public bool TryReadMethodBody(MethodDefinitionModel method, [NotNullWhen(true)] out CilMethodBody? body)
    {
        ArgumentNullException.ThrowIfNull(method);
        _ledger.Add(method.Key);
        return _inner.TryReadMethodBody(method, out body);
    }

    public bool TryReadMethodBody(MethodInstanceModel method, [NotNullWhen(true)] out CilMethodBody? body)
    {
        ArgumentNullException.ThrowIfNull(method);
        _ledger.Add(method.Definition.Key);
        return _inner.TryReadMethodBody(method, out body);
    }
}
