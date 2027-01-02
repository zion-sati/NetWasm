// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Runtime.InteropServices.WebAssembly
{
    using System.Runtime.InteropServices.Concurrency;
    using System.Threading;
    using System.Threading.Tasks;

    // The built-ins of a stream type whose copies can be cancelled.
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public abstract class WitCancellableStreamIntrinsics : WitStreamIntrinsics
    {
        // Ends the read in progress and gives its result, as Read does.
        public abstract int CancelRead(int readable);

        // Ends the write in progress and gives its result, as Write does.
        public abstract int CancelWrite(int writable);
    }

    // How a stream reader waits for a read the host has not finished.
    internal interface IWitBlockedRead
    {
        internal const int Blocked = -1;

        // The result of a read that ended before any byte arrived.
        internal const int Cancelled = 2;

        // The read's result, as WitStreamIntrinsics.Read gives it.
        Task<int> Await(CancellationToken cancellationToken);

        // The same, blocking the program. `ended` ends the read early if it can.
        int AwaitInPlace(Func<bool> ended);

        // Ends the read early if it can.
        void End();

        // Blocks the program until the read that Await waits for has completed, which its token and `ended` end early if they
        // can. False if there is none, or it cannot. When the wait fails, End completes the read.
        bool FinishInPlace(Func<bool> ended);
    }

    // A read that ends only when bytes arrive or the writer drops the stream.
    internal sealed class WitBlockedRead(int readable) : IWitBlockedRead
    {
        public Task<int> Await(CancellationToken cancellationToken) =>
            CanonicalAbi.AwaitCopy(readable, IWitBlockedRead.Blocked);

        public int AwaitInPlace(Func<bool> ended) =>
            unchecked((int)WasiPlatformServicesComposition.CreateWaitableEventAwaiter().Await(readable));

        public void End()
        {
        }

        public bool FinishInPlace(Func<bool> ended) => false;
    }

    // A read its token can end. The bytes that had arrived are not lost: the read returns them.
    internal sealed class CancellableWitBlockedRead(int readable, WitCancellableStreamIntrinsics intrinsics) : IWitBlockedRead
    {
        private CancellableWait? _wait;
        private CancellationToken _token;

        // What ends the wait of FinishInPlace early, during it, and whether that wait failed.
        private Func<bool>? _finishing;
        private bool _failed;

        public Task<int> Await(CancellationToken cancellationToken)
        {
            _token = cancellationToken;
            _wait = CanonicalAbi.CancellableCopy(readable, EndCopy);
            return _wait?.EndFromLoopWith(cancellationToken) ??
                Task.FromResult(AwaitInPlace(() => cancellationToken.IsCancellationRequested));
        }

        public int AwaitInPlace(Func<bool> ended) =>
            PlatformServices.AwaitCopyInPlace(readable, ended, () => intrinsics.CancelRead(readable));

        public void End()
        {
            if (_failed)
            {
                // The host no longer has the read, and the event loop does not wait for it.
                _wait!.Complete(IWitBlockedRead.Cancelled);
            }
            else
            {
                _wait?.CancelFromLoop();
            }
        }

        // Cancelling takes the read from the event loop; here its result is then waited for instead. What cannot wait
        // is refused first, as the event loop no longer has the read after that. So is a token's callback, which runs during
        // the wait, and could only wait for the same read.
        public bool FinishInPlace(Func<bool> ended)
        {
            if (_finishing is not null || _wait is null || _wait.Completion.IsCompleted || PlatformWorld.HasHostEventLoop())
            {
                return false;
            }

            SynchronousExportScope.RequireWait();
            _finishing = () => _token.IsCancellationRequested || ended();
            try
            {
                _wait.Cancel();
            }
            catch
            {
                _failed = true;
                throw;
            }
            finally
            {
                _finishing = null;
            }

            return true;
        }

        // A read that has ended already is cancelled even where nothing can end the wait early.
        private int EndCopy() =>
            _finishing is { } ended && !ended() ? AwaitInPlace(ended) : intrinsics.CancelRead(readable);
    }
}
