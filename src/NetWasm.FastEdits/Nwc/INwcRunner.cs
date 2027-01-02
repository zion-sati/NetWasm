// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Threading;
using System.Threading.Tasks;

namespace NetWasm.FastEdits.Nwc;

internal interface INwcRunner
{
    // Compiles the edit in the folder of this name, then asks whether to keep it. The result is what nwc shows, or null if
    // the edit is not kept. Fails with a BuildNeededException if nwc leaves it to a build. It has ended when this returns.
    Task<ImmutableArray<string>?> RunAsync(NwcCommand command, string edit, Func<Task<bool>> mayKeep, CancellationToken cancellationToken);
}
