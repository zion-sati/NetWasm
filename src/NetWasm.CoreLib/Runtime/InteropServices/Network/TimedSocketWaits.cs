// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Runtime.InteropServices.Network;

using System.Runtime.InteropServices.Concurrency;
using Imports = WasiNetworkImports;

// The waits of a transfer that has a deadline: each ends by cancelling the copy or the call that is still in progress at the
// deadline. The host answers a cancel with what it had already done, so bytes and datagrams that came first are kept, and
// the transfer is over when the wait ends.
internal sealed class TimedSocketWaits(
    SocketDeadline deadline, IInterruptibleAwaiter copies, IInterruptibleSubtaskAwaiter subtasks)
{
    private readonly Func<bool> _ended = deadline.HasPassed;

    // A blocked copy's result, or the cancelled copy's.
    internal uint AwaitRead(int readable) =>
        copies.TryAwait(readable, _ended, out var progress) ? progress : unchecked((uint)Imports.CancelReadBytes(readable));

    internal uint AwaitWrite(int writable) =>
        copies.TryAwait(writable, _ended, out var progress) ? progress : unchecked((uint)Imports.CancelWriteBytes(writable));

    // Whether the call of this status returned, so its result is there; false when it was cancelled first.
    internal bool AwaitReturn(int status) => subtasks.AwaitFinalState(status, _ended) == PlatformServices.SubtaskReturned;
}
