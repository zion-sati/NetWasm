// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.FastEdits.Sessions;

namespace NetWasm.FastEdits.Hosting;

internal interface ISessionNoteReader
{
    // Fails with a BuildNeededException if the last build left none.
    SessionNote Read();
}
