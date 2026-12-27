// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Build.HotReload;

internal interface IProcessExitReader
{
    // Whether the process of that ID has ended. Throws what the system says of one it does not have, or does not show.
    bool HasExited(int processId);
}
