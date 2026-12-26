// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Runtime.InteropServices.Concurrency;

// Synchronous waits for the platform services' blocking APIs. No managed code
// runs while waitable-set.wait blocks, so waits never nest and one set, created
// on first use, serves every wait. Only an async-typed task may block: inside a
// synchronous WIT export, before it returns, the wait throws instead of letting
// the host trap. A host that cannot suspend the guest (NetWasm's raw JavaScript
// host) answers a wait with no event, and the wait throws.
internal sealed class WaitableEventAwaiter : IWaitableEventAwaiter, IWaitablePairAwaiter
{
    private const int EventNone = 0;

    private readonly IWasiWaitableSetCreateInvoker _create;
    private readonly IWasiWaitableJoinInvoker _join;
    private readonly IWasiWaitableSetWaitInvoker _wait;
    private int _set;

    internal WaitableEventAwaiter(
        IWasiWaitableSetCreateInvoker create,
        IWasiWaitableJoinInvoker join,
        IWasiWaitableSetWaitInvoker wait)
    {
        _create = create ?? throw new ArgumentNullException();
        _join = join ?? throw new ArgumentNullException();
        _wait = wait ?? throw new ArgumentNullException();
    }

    public uint Await(int waitable)
    {
        var waited = AwaitEither(waitable, IWaitablePairAwaiter.NoWaitable);
        if (waited.Waitable != waitable)
        {
            throw new InvalidOperationException();
        }

        return waited.Payload;
    }

    public WaitableEvent AwaitEither(int first, int second)
    {
        if (first == 0)
        {
            throw new ArgumentOutOfRangeException();
        }

        WebAssembly.SynchronousExportScope.RequireWait();
        if (_set == 0)
        {
            _set = _create.Create();
        }

        // The built-ins trap rather than throw, so the waitables always leave the set.
        _join.Join(first, _set);
        if (second != IWaitablePairAwaiter.NoWaitable)
        {
            _join.Join(second, _set);
        }

        var waited = _wait.Wait(_set);
        _join.Join(first, 0);
        if (second != IWaitablePairAwaiter.NoWaitable)
        {
            _join.Join(second, 0);
        }

        if (waited.Code == EventNone)
        {
            // A build whose files answer at once has no async method that waits for a file either.
            throw new PlatformNotSupportedException(PlatformWorld.HasHostEventLoop() && !PlatformWorld.HostFilesCanComeLater()
                ? "This host cannot wait: use an async method, and for late files a NetWasmJavaScriptModule that serves wasi:filesystem/preopens."
                : "This host cannot suspend the program to wait; use an async method (File.ReadAllBytesAsync etc. for files) or a component host.");
        }

        return waited;
    }
}
