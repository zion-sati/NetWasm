// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.FastEdits.Edits;
using NetWasm.FastEdits.Sessions;

namespace NetWasm.FastEdits.Hosting;

internal interface ISessionComposer
{
    // For the first build that can be read. Its note says where the C# compiler is.
    (ISessionOpener Opener, IEditLoop Edits) Compose(SessionNote first);
}
