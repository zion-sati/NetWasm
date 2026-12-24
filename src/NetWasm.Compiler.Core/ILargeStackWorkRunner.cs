// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Core;

/// <summary>Runs compiler work on threads with a large stack.</summary>
public interface ILargeStackWorkRunner
{
    /// <summary>
    /// Runs <paramref name="body"/> once for each index below <paramref name="count"/>, on large-stack threads, and
    /// returns when all have finished. On a large-stack thread the caller runs items too, taking the next one until
    /// none is left, and then waits only for items other threads are running. Items must not wait for each other:
    /// one may run after another on the same thread. A body's exception is rethrown here, the lowest index's first.
    /// A host without threads cannot start them: callers keep their work on the calling thread there.
    /// </summary>
    void Run(int count, Action<int> body);
}
