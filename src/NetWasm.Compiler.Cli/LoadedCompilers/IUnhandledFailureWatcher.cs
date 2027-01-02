// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

internal interface IUnhandledFailureWatcher
{
    // Until disposed, tells of an exception that no thread handled, right before .NET ends the process.
    IDisposable Watch(Action<Exception> fails);
}
