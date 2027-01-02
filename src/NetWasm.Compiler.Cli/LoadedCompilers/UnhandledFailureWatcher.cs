// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

/// <param name="add">Adds a handler to the event of .NET, and <paramref name="remove"/> takes it away.</param>
internal sealed class UnhandledFailureWatcher(Action<UnhandledExceptionEventHandler> add, Action<UnhandledExceptionEventHandler> remove) : IUnhandledFailureWatcher
{
    private readonly Action<UnhandledExceptionEventHandler> _add = add ?? throw new ArgumentNullException(nameof(add));
    private readonly Action<UnhandledExceptionEventHandler> _remove = remove ?? throw new ArgumentNullException(nameof(remove));

    public static UnhandledFailureWatcher OfThisProcess() =>
        new(static handler => AppDomain.CurrentDomain.UnhandledException += handler, static handler => AppDomain.CurrentDomain.UnhandledException -= handler);

    public IDisposable Watch(Action<Exception> fails)
    {
        ArgumentNullException.ThrowIfNull(fails);
        void Tell(object sender, UnhandledExceptionEventArgs failure) => fails((Exception)failure.ExceptionObject);
        _add(Tell);
        return new Watched(() => _remove(Tell));
    }

    private sealed class Watched(Action end) : IDisposable
    {
        public void Dispose() => end();
    }
}
