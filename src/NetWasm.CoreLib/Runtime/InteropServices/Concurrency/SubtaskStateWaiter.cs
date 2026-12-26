// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Threading;
using System.Threading.Tasks;

namespace System.Runtime.InteropServices.Concurrency;

// Waits for a call to the host on the event loop, for the state it ended in: the call's buffers may then go.
internal interface ISubtaskStateWaiter
{
    Task<int> WaitAsync(int status, CancellationToken cancellationToken);
}

internal sealed class SubtaskStateWaiter : ISubtaskStateWaiter
{
    public Task<int> WaitAsync(int status, CancellationToken cancellationToken) =>
        PlatformServices.AwaitSubtask(status, cancellationToken);

    // The other states are those of a call that was cancelled before it returned.
    internal static void ThrowUnlessReturned(int state, CancellationToken cancellationToken)
    {
        if (state != PlatformServices.SubtaskReturned)
        {
            throw new OperationCanceledException(cancellationToken);
        }
    }
}
