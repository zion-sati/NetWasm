// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.Loops;

// The loop condition readers in turn: the first that recognizes the condition's shape reads it.
internal sealed class ByRefLoopConditionReaders(params IByRefLoopConditionReader[] readers) : IByRefLoopConditionReader
{
    private readonly ImmutableArray<IByRefLoopConditionReader> _readers = readers is null
        ? throw new ArgumentNullException(nameof(readers))
        : [.. readers];

    public ByRefLoopCondition? Read(ByRefLoop loop)
    {
        ArgumentNullException.ThrowIfNull(loop);
        foreach (var reader in _readers)
        {
            if (reader.Read(loop) is { } read) return read;
        }
        return null;
    }
}
