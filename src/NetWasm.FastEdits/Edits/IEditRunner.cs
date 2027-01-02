// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Threading;
using System.Threading.Tasks;

namespace NetWasm.FastEdits.Edits;

internal interface IEditRunner
{
    // Brings the page to what is on disk. Without a result the state is still the one from before.
    Task<EditResult> RunAsync(SessionState state, CancellationToken cancellationToken);
}
