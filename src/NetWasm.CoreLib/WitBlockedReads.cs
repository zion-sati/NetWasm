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
    }

    // A read its token can end. The bytes that had arrived are not lost: the read returns them.
    internal sealed class CancellableWitBlockedRead(int readable, WitCancellableStreamIntrinsics intrinsics) : IWitBlockedRead
    {
        private CancellableWait? _wait;

        public Task<int> Await(CancellationToken cancellationToken)
        {
            _wait = CanonicalAbi.CancellableCopy(readable, () => intrinsics.CancelRead(readable));
            return _wait?.EndFromLoopWith(cancellationToken) ??
                Task.FromResult(AwaitInPlace(() => cancellationToken.IsCancellationRequested));
        }

        public int AwaitInPlace(Func<bool> ended) =>
            PlatformServices.AwaitCopyInPlace(readable, ended, () => intrinsics.CancelRead(readable));

        public void End() => _wait?.CancelFromLoop();
    }
}
