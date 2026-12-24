// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Runtime.InteropServices.Concurrency;

internal interface IInterruptibleSubtaskAwaiter
{
    // Blocks until the call of this status ends, or cancels it at `ended`; the final state of its subtask, which is dropped.
    int AwaitFinalState(int status, Func<bool> ended);
}
