// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Runtime.InteropServices.Concurrency;

internal interface IInterruptibleAwaiter
{
    // Blocks until the waitable has an event, whose payload it gives, or until `ended`, which leaves the waitable's
    // operation in progress and gives false.
    bool TryAwait(int waitable, Func<bool> ended, out uint payload);
}
