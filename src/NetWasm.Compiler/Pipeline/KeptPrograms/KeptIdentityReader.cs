// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

internal sealed class KeptIdentityReader : IKeptIdentityReader
{
    public UnitQueryIdentities Read(KeptProgramReader reader)
    {
        ArgumentNullException.ThrowIfNull(reader);
        return new(Named(reader, reader.Type, static type => type.CanonicalName), Named(reader, reader.Field, static field => field.CanonicalName),
            Named(reader, reader.Method, static method => method.CanonicalName));
    }

    private static Dictionary<string, T> Named<T>(KeptProgramReader reader, Func<T> read, Func<T, string> name)
    {
        var items = reader.Many(read);
        var named = new Dictionary<string, T>(items.Length, StringComparer.Ordinal);
        foreach (var item in items) named.Add(name(item), item);
        return named;
    }
}
