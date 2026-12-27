// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Threading;
using NetWasm.FastEdits.Edits;

namespace NetWasm.FastEdits.Checks;

internal interface IEditChecker
{
    // Fails with a NoFastEditsException if a build would give the page something else.
    void Check(SessionState state, CancellationToken cancellationToken);
}
