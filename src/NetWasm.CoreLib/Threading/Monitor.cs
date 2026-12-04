// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Adapted from System.Private.CoreLib Monitor for a single managed reactor.

using System.Runtime.CompilerServices;

namespace System.Threading;

public static class Monitor
{
    // NetWasm currently has one managed execution reactor. A held monitor is
    // therefore always owned by that reactor and every repeated entry is
    // reentrant. Keep only live acquisitions so released objects are not rooted.
    private static LockState? s_locks;

    public static void Enter(object obj)
    {
        var lockTaken = false;
        Enter(obj, ref lockTaken);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void Enter(object obj, ref bool lockTaken)
    {
        ValidateLockTaken(lockTaken);
        ArgumentNullException.ThrowIfNull(obj);
        Acquire(obj);
        lockTaken = true;
    }

    public static bool TryEnter(object obj)
    {
        var lockTaken = false;
        TryEnter(obj, 0, ref lockTaken);
        return lockTaken;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void TryEnter(object obj, ref bool lockTaken) =>
        TryEnter(obj, 0, ref lockTaken);

    public static bool TryEnter(object obj, int millisecondsTimeout)
    {
        var lockTaken = false;
        TryEnter(obj, millisecondsTimeout, ref lockTaken);
        return lockTaken;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void TryEnter(object obj, int millisecondsTimeout, ref bool lockTaken)
    {
        ValidateLockTaken(lockTaken);
        ArgumentNullException.ThrowIfNull(obj);
        if (millisecondsTimeout < Timeout.Infinite)
            throw new ArgumentOutOfRangeException(nameof(millisecondsTimeout));

        Acquire(obj);
        lockTaken = true;
    }

    public static bool TryEnter(object obj, TimeSpan timeout)
    {
        var lockTaken = false;
        TryEnter(obj, timeout, ref lockTaken);
        return lockTaken;
    }

    public static void TryEnter(object obj, TimeSpan timeout, ref bool lockTaken)
    {
        ValidateLockTaken(lockTaken);
        TryEnter(obj, MillisecondsTimeoutFromTimeSpan(timeout), ref lockTaken);
    }

    // Not inlined, so the compiler finds every call of it (MonitorOwnershipFactProgramReducer): an exit its caller's own
    // entry does not provably precede can find its object not entered, and throws then.
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Exit(object obj)
    {
        ArgumentNullException.ThrowIfNull(obj);
        Release(obj);
    }

    // The exit of a lock statement, and of an Enter of a method's argument that precedes it on every path through a
    // method without loops: the compiler calls it in place of Exit there (MonitorExitPairingRewriter), as the caller
    // holds the monitor. It finds its object entered.
    internal static void ExitHeld(object obj)
    {
        ArgumentNullException.ThrowIfNull(obj);
        Release(obj);
    }

    // Not inlined, so the compiler finds every call of it, through Wait, Pulse and PulseAll too.
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool IsEntered(object obj)
    {
        ArgumentNullException.ThrowIfNull(obj);
        for (var state = s_locks; state is not null; state = state.Next)
            if (ReferenceEquals(state.Target, obj))
                return true;
        return false;
    }

    // As on .NET 11's single-threaded runtimes (dotnet/runtime v11.0.0, #135987), a wait
    // that does not block returns at once: nothing else can pulse the monitor, so it reports
    // a timeout. A wait that would block needs another managed thread to pulse it.
    public static bool Wait(object obj) => Wait(obj, Timeout.Infinite);

    public static bool Wait(object obj, int millisecondsTimeout)
    {
        ArgumentNullException.ThrowIfNull(obj);
        if (millisecondsTimeout < Timeout.Infinite)
            throw new ArgumentOutOfRangeException(nameof(millisecondsTimeout));
        if (!IsEntered(obj))
            throw new SynchronizationLockException();
        if (millisecondsTimeout != 0)
            throw BlockingNotSupported();
        return false;
    }

    public static bool Wait(object obj, TimeSpan timeout) =>
        Wait(obj, MillisecondsTimeoutFromTimeSpan(timeout));
    public static bool Wait(object obj, int millisecondsTimeout, bool exitContext) =>
        Wait(obj, millisecondsTimeout);
    public static bool Wait(object obj, TimeSpan timeout, bool exitContext) =>
        Wait(obj, MillisecondsTimeoutFromTimeSpan(timeout));

    // Pulsing wakes the monitor's waiters, and a single reactor never has one waiting.
    public static void Pulse(object obj) => RequireEntered(obj);
    public static void PulseAll(object obj) => RequireEntered(obj);

    private static void RequireEntered(object obj)
    {
        if (!IsEntered(obj))
            throw new SynchronizationLockException();
    }

    // Whether the program can observe which objects are entered: true, which the compiler folds to false once nothing
    // reachable calls Exit or IsEntered (MonitorOwnershipFactProgramReducer). Then every exit is one its caller's entry
    // precedes, so it finds its object entered, and nothing asks; entering and exiting only check their arguments, and the
    // list of entered objects goes. A call, so the compiler finds it after it has inlined small calls.
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool OwnershipObserved() => true;

    private static void Acquire(object obj)
    {
        if (!OwnershipObserved())
            return;
        for (var state = s_locks; state is not null; state = state.Next)
        {
            if (!ReferenceEquals(state.Target, obj))
                continue;
            state.RecursionCount++;
            return;
        }

        s_locks = new LockState(obj, s_locks);
    }

    private static void Release(object obj)
    {
        if (!OwnershipObserved())
            return;
        LockState? previous = null;
        for (var state = s_locks; state is not null; state = state.Next)
        {
            if (!ReferenceEquals(state.Target, obj))
            {
                previous = state;
                continue;
            }

            if (--state.RecursionCount == 0)
            {
                if (previous is null)
                    s_locks = state.Next;
                else
                    previous.Next = state.Next;
                state.Target = null;
                state.Next = null;
            }
            return;
        }

        throw new SynchronizationLockException();
    }

    private static int MillisecondsTimeoutFromTimeSpan(TimeSpan timeout)
    {
        var milliseconds = (long)timeout.TotalMilliseconds;
        if (milliseconds < Timeout.Infinite || milliseconds > int.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(timeout));
        return (int)milliseconds;
    }

    private static void ValidateLockTaken(bool lockTaken)
    {
        if (lockTaken)
            throw new ArgumentException("The lockTaken argument must be false.", nameof(lockTaken));
    }

    private static PlatformNotSupportedException BlockingNotSupported() => new(
        "A monitor wait that blocks requires managed threads.");

    private sealed class LockState(object target, LockState? next)
    {
        internal object? Target { get; set; } = target;
        internal LockState? Next { get; set; } = next;
        internal int RecursionCount { get; set; } = 1;
    }
}
