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

        // The read's result, as WitStreamIntrinsics.Read gives it.
        Task<int> Await(CancellationToken cancellationToken);

        // The same, blocking the program. `ended` ends the read early if it can.
        int AwaitInPlace(Func<bool> ended);

        // Ends the read early if it can.
        void End();

        // Blocks the program until the read that Await waits for has completed. False if there is none, or it cannot.
        bool FinishInPlace();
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

        public bool FinishInPlace() => false;
    }

    // A read its token can end. The bytes that had arrived are not lost: the read returns them.
    internal sealed class CancellableWitBlockedRead(int readable, WitCancellableStreamIntrinsics intrinsics) : IWitBlockedRead
    {
        private CancellableWait? _wait;
        private CancellationToken _token;
        private bool _finishing;

        public Task<int> Await(CancellationToken cancellationToken)
        {
            _token = cancellationToken;
            _wait = CanonicalAbi.CancellableCopy(
                readable, () => _finishing ? AwaitInPlace(() => _token.IsCancellationRequested) : intrinsics.CancelRead(readable));
            return _wait?.EndFromLoopWith(cancellationToken) ??
                Task.FromResult(AwaitInPlace(() => cancellationToken.IsCancellationRequested));
        }

        public int AwaitInPlace(Func<bool> ended) =>
            PlatformServices.AwaitCopyInPlace(readable, ended, () => intrinsics.CancelRead(readable));

        public void End() => _wait?.CancelFromLoop();

        // Cancelling takes the read from the event loop; here its result is then waited for instead. What cannot wait
        // is refused first, as the event loop no longer has the read after that.
        public bool FinishInPlace()
        {
            if (_wait is null || _wait.Completion.IsCompleted || PlatformWorld.HasHostEventLoop())
            {
                return false;
            }

            SynchronousExportScope.RequireWait();
            _finishing = true;
            try
            {
                _wait.Cancel();
            }
            finally
            {
                _finishing = false;
            }

            return true;
        }
    }
}
