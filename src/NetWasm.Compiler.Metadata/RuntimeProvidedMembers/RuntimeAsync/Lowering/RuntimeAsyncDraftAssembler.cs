// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal sealed class RuntimeAsyncDraftAssembler : IRuntimeAsyncDraftAssembler
{
    public CilBodyDraft Assemble(
        CilBodyDraft source,
        RuntimeAsyncLocals locals,
        IReadOnlyList<CilBodyLocal> siteLocals,
        RuntimeAsyncComposedBody body,
        IReadOnlyDictionary<int, CilBodyLabel> runStarts) =>
        new(
            [.. source.Locals, locals.Mode, locals.Execution, locals.Token, locals.Synchronization, locals.Returned,
                .. body.Frame is null ? [] : new[] { body.Frame }, locals.State, locals.Suspending, locals.Exception, locals.Faulted,
                .. locals.Result is null ? [] : new[] { locals.Result },
                .. body.Guard.UsesDirect ? new[] { locals.Direct } : [],
                .. siteLocals],
            [.. body.Elements],
            [.. source.Regions.Select((region, index) => runStarts.TryGetValue(index, out var runStart)
                    ? region with { TryStart = runStart }
                    : region),
                .. body.Guard.Region is { } guardRegion ? [guardRegion] : Array.Empty<CilBodyRegion>()])
        {
            InitializesLocals = source.InitializesLocals,
        };
}
