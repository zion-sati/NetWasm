// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.LoadedCompilers;

internal interface IProcessExitWaiter
{
    // Whether it ended within the time.
    bool Wait(RunningProcess process, TimeSpan limit);
}
