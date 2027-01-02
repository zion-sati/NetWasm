// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.IO.Hashing;
using System.Runtime.InteropServices;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.CalleeFacts;

internal sealed class CallerViewFingerprinter(ImmutableArray<ICalleeFactReader> facts) : ICallerViewFingerprinter
{
    private readonly ImmutableArray<ICalleeFactReader> _facts = facts.IsDefault ? throw new ArgumentNullException(nameof(facts)) : facts;

    public UInt128 Fingerprint(MethodInstanceModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        var hash = new XxHash128();
        for (var index = 0; index < _facts.Length; index++)
        {
            if (_facts[index].Read(method) is not { } fact) continue;
            hash.Append(MemoryMarshal.AsBytes<int>([index, fact.Length]));
            hash.Append(MemoryMarshal.AsBytes(fact.AsSpan()));
        }
        return hash.GetCurrentHashAsUInt128();
    }
}
