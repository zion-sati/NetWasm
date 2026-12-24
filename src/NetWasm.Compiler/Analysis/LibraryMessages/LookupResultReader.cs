// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.LibraryMessages;

internal sealed class LookupResultReader(ILookupKindReader kinds, ILibraryStringTable strings) : ILookupResultReader
{
    private readonly ILookupKindReader _kinds = kinds ?? throw new ArgumentNullException(nameof(kinds));
    private readonly ILibraryStringTable _strings = strings ?? throw new ArgumentNullException(nameof(strings));

    public string? Read(MethodInstanceModel lookup, string key)
    {
        ArgumentNullException.ThrowIfNull(lookup);
        ArgumentNullException.ThrowIfNull(key);
        return _kinds.Read(lookup) switch
        {
            { ReturnsKey: true } => key,
            { Table: { } table } => _strings.Find(table, key),
            _ => null,
        };
    }
}
