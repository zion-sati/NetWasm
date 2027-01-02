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
            bool answered;
            uint payload;
            try
            {
                answered = _awaiter.TryAwait(subtask, ended, out payload);
            }
            // A token's callback that throws ends the call as its token does. A synchronous export's refusal stays an
            // exception the program can catch: cancelling would trap there.
            catch when (!WebAssembly.SynchronousExportScope.KeepsFreedBlocks)
            {
                _cancel.Cancel(subtask);
                _drop.Drop(subtask);
                throw;
            }

            state = answered ? unchecked((int)payload) : _cancel.Cancel(subtask);
        }

        _drop.Drop(subtask);
        return state;
    }
}
