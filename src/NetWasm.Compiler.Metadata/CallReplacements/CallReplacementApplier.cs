// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Metadata.CallReplacements;

public sealed class CallReplacementApplier(ICallReplacementResolverFactory resolvers) : ICallReplacementApplier
{
    private readonly ICallReplacementResolverFactory _resolvers = resolvers ??
        throw new ArgumentNullException(nameof(resolvers));

    public IMetadataCompilationLease Apply(IMetadataCompilationLease program, ImmutableArray<CallReplacement> replacements)
    {
        ArgumentNullException.ThrowIfNull(program);
        if (replacements.IsDefaultOrEmpty)
            return program;
        try
        {
            return new CallReplacingCompilationLease(program, _resolvers.Create(program.Snapshot).Resolve(replacements));
        }
        catch
        {
            program.Dispose();
            throw;
        }
    }
}
