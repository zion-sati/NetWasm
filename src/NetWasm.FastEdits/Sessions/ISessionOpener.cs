// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Threading;
using NetWasm.FastEdits.Edits;

namespace NetWasm.FastEdits.Sessions;

internal interface ISessionOpener
{
    // Where the edits after this build start. Fails with a NoFastEditsException if the same sources give another assembly here.
    SessionState Open(SessionNote note, CancellationToken cancellationToken);
}
