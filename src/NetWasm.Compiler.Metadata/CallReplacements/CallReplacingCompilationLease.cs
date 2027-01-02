// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.CallReplacements;

// A loaded program whose method bodies are read with these calls replaced.
internal sealed class CallReplacingCompilationLease : IMetadataCompilationLease
{
    private readonly IMetadataCompilationLease _program;
    private readonly MetadataCompilationSnapshot _snapshot;

    public CallReplacingCompilationLease(
        IMetadataCompilationLease program, ImmutableDictionary<CallReplacementSite, EntityKey> replacements)
    {
        _program = program ?? throw new ArgumentNullException(nameof(program));
        ArgumentNullException.ThrowIfNull(replacements);
        _snapshot = program.Snapshot with { CallReplacements = replacements };
    }

    public MetadataCompilationSnapshot Snapshot
    {
        get
        {
            // Fails once the program is disposed.
            _ = _program.Snapshot;
            return _snapshot;
        }
    }

    public void Dispose() => _program.Dispose();
}
