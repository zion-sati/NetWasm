// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Runtime.InteropServices.WebAssembly
{
    using System.Threading;
    using System.Threading.Tasks;

    // Whose turn it is to read a stream: one read has it, and those started meanwhile get it after, in the order they
    // started.
    internal sealed class WitReadTurns
    {
        private WitReadTurn? _first;
        private WitReadTurn? _last;
        private bool _passing;

        // Whether a read waits for the host, or others wait for their turn. A read that ends as soon as it starts, with nobody
        // waiting, needs no turn: no other can start meanwhile.
        internal bool Taken { get; private set; }

        internal void Take() => Taken = true;

        // The turn a read waits for, behind the one that has it.
        internal WitReadTurn Enqueue(CancellationToken cancellationToken)
        {
            var turn = new WitReadTurn();
            turn.Registration = cancellationToken.UnsafeRegister(
                static turn => ((WitReadTurn)turn!).TrySetResult(IWitBlockedRead.Cancelled), turn);
            if (_first is null)
            {
                _first = turn;
            }
            else
            {
                _last!.Next = turn;
            }

            return _last = turn;
        }

        // The next read starts from the event loop, after this one's caller has its result: reads complete in order.
        internal void PassOn()
        {
            Taken = _first is not null;
            if (Taken)
            {
                _passing = true;
                PlatformServices.Scheduler.Post(() => StartNext());
            }
        }

        // Starts the next read if the turn has been passed on to it. A synchronous read may have done so already.
        internal bool StartNext()
        {
            if (!_passing)
            {
                return false;
            }

            _passing = false;
            var turn = _first!;
            _first = turn.Next;
            turn.Registration.Dispose();

            // A read cancelled while it waited gives its turn to the one after it.
            if (!turn.TrySetResult(0))
            {
                PassOn();
            }

            return true;
        }
    }

    // Completes when the read has its turn, or with IWitBlockedRead.Cancelled if it was cancelled first.
    internal sealed class WitReadTurn : TaskCompletionSource<int>
    {
        internal WitReadTurn? Next;

        internal CancellationTokenRegistration Registration;
    }
}
