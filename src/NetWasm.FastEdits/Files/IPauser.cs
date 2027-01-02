// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Threading;

namespace NetWasm.FastEdits.Files;

internal interface IPauser
{
    void Pause(TimeSpan time, CancellationToken cancellationToken);
}
