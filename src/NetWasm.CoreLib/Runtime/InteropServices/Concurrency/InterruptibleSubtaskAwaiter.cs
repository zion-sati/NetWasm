// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Runtime.InteropServices.Concurrency;

// A synchronous call's subtask, which is cancelled if the wait for it ends first.
internal sealed class InterruptibleSubtaskAwaiter : IInterruptibleSubtaskAwaiter
{
    private const int Starting = 0;
    private const int Started = 1;
    private const int Returned = 2;

    private readonly IInterruptibleAwaiter _awaiter;
    private readonly IWasiSubtaskCancelInvoker _cancel;
    private readonly IWasiSubtaskDropInvoker _drop;

    internal InterruptibleSubtaskAwaiter(
        IInterruptibleAwaiter awaiter, IWasiSubtaskCancelInvoker cancel, IWasiSubtaskDropInvoker drop)
    {
        _awaiter = awaiter ?? throw new ArgumentNullException();
        _cancel = cancel ?? throw new ArgumentNullException();
        _drop = drop ?? throw new ArgumentNullException();
    }

    public int AwaitFinalState(int status, Func<bool> ended)
    {
        var state = status & 0xF;
        if (state == Returned)
        {
            return state;
        }

        var subtask = status >> 4;
        while (state is Starting or Started)
        {
            state = _awaiter.TryAwait(subtask, ended, out var payload)
                ? unchecked((int)payload)
                : _cancel.Cancel(subtask);
        }

        _drop.Drop(subtask);
        return state;
    }
}
