// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.LibraryMessages;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.CalleeFacts;

// What the string of a caller's caller comes from (LookupResultReader).
internal sealed class LookupFactReader(ILookupKindReader lookups) : ICalleeFactReader
{
    private readonly ILookupKindReader _lookups = lookups ?? throw new ArgumentNullException(nameof(lookups));

    public string? Read(MethodInstanceModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        return _lookups.Read(method) switch
        {
            { ReturnsKey: true } => "its key",
            { Table: { } table } => table.CanonicalName,
            _ => null,
        };
    }
}
