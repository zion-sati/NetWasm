// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness;

// Each case holds a fresh object across a call whose only collection is the allocation of an exception: one the runtime
// raises or one a throw helper creates. Where the callee catches it and returns, the caller continues after that
// collection, so it must have published what it holds; where the exception leaves the callee, the caller's handlers,
// filters and finally blocks read what they hold after it. With a collection before every allocation, and garbage that
// reuses freed memory after it, an object collected too early reads back wrong.
public sealed class ThrowOnlyCalleeRootsGcTests(CorrectnessTestRunner runner)
{
    public static TheoryData<string> Cases() =>
    [
        "CaughtRuntimeException", "CaughtByFilter", "CaughtInConstructor", "CaughtHelperException", "CaughtInlineThrow",
        "CaughtTwoFramesDown",
        "AsyncFaultedByHelper", "EscapingIntoCatch", "EscapingIntoFilter", "EscapingThroughFinally",
        "EscapingTwoFrames", "NormalPath", "AsyncThrowsAfterSuspending", "AsyncNeverReturnsNormally",
        "AsyncSuspendsUnderFinally",
    ];

    [Theory]
    [MemberData(nameof(Cases))]
    public void WhatTheCallerHoldsSurvivesTheExceptionsAllocation(string name) =>
        runner.Run(new("ThrowOnlyCallee" + name, "ThrowOnlyCallee", Source.Replace("CASE", name, StringComparison.Ordinal), [41])
        {
            ExpectedReturnValue = 42,
            RequiredRuntimeCapabilities = OracleRuntimeCapabilities.GarbageCollection,
            CollectsAtEveryAllocation = true,
            ExposesLegacyTrace = false,
            Matrix = new(CorpusMatrixProfile.Extended, Backend: CorpusExecutionBackend.Linked),
        });

    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;
        using System.Threading.Tasks;

        namespace ThrowOnlyCallee;

        public sealed class Holder
        {
            public int Value;

            public Holder(int value) => Value = value;
        }

        // Its constructor catches the NullReferenceException the runtime raises, and reads nothing of itself after.
        public sealed class Reader
        {
            public int Value;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public Reader(Holder? holder, int value)
            {
                Value = value;
                try
                {
                    Value = holder!.Value;
                }
                catch (NullReferenceException)
                {
                }
            }
        }

        public static class EntryPoint
        {
            private static Holder? s_missing;
            private static Holder? s_sink;

            // Garbage that reuses what a collection freed.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Churn()
            {
                for (var index = 0; index < 64; index++) s_sink = new Holder(-1 - index);
            }

            // Allocates nothing; the holder escapes into it, so no optimization removes its allocation.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Escape(Holder holder)
            {
                if (holder.Value < 0) s_sink = holder;
            }

            // Allocates only the exception it throws.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Validate(Holder? holder)
            {
                if (holder is null) ThrowMissing();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void ThrowMissing() => throw new ArgumentNullException("holder");

            // Allocates nothing itself; the runtime allocates the NullReferenceException it catches.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static bool TryRead(Holder? holder)
            {
                try
                {
                    return holder!.Value >= 0;
                }
                catch (NullReferenceException)
                {
                    return false;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static bool Takes(Exception exception) => exception is NullReferenceException;

            // Its filter takes the NullReferenceException the runtime raises, and its handler returns.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static bool TryReadFiltered(Holder? holder)
            {
                try
                {
                    return holder!.Value >= 0;
                }
                catch (Exception exception) when (Takes(exception))
                {
                    return false;
                }
            }

            // Catches what a throw helper threw.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static bool TryValidate(Holder? holder)
            {
                try
                {
                    Validate(holder);
                    return true;
                }
                catch (ArgumentNullException)
                {
                    return false;
                }
            }

            // Catches what it threw itself.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static bool TryThrowInline(Holder? holder)
            {
                try
                {
                    if (holder is null) throw new ArgumentNullException(nameof(holder));
                    return true;
                }
                catch (ArgumentNullException)
                {
                    return false;
                }
            }

            // Lets the helper's exception pass; its caller catches it.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void ValidateTwice(Holder? holder)
            {
                Validate(holder);
                Validate(holder);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static bool TryValidateTwice(Holder? holder)
            {
                try
                {
                    ValidateTwice(holder);
                    return true;
                }
                catch (ArgumentNullException)
                {
                    return false;
                }
            }

            // Its task holds what the helper threw.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static async Task<bool> ValidateAsync(Holder? holder)
            {
                Validate(holder);
                return true;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int CaughtRuntimeException(int value)
            {
                var keep = new Holder(value);
                Escape(keep);
                var read = TryRead(s_missing);
                Churn();
                return read ? -1 : keep.Value;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int CaughtByFilter(int value)
            {
                var keep = new Holder(value);
                Escape(keep);
                var read = TryReadFiltered(s_missing);
                Churn();
                return read ? -1 : keep.Value;
            }

            // The new object itself is what the caller holds.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int CaughtInConstructor(int value)
            {
                var reader = new Reader(s_missing, value);
                Churn();
                return reader.Value;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int CaughtHelperException(int value)
            {
                var keep = new Holder(value);
                Escape(keep);
                var valid = TryValidate(s_missing);
                Churn();
                return valid ? -1 : keep.Value;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int CaughtInlineThrow(int value)
            {
                var keep = new Holder(value);
                Escape(keep);
                var valid = TryThrowInline(s_missing);
                Churn();
                return valid ? -1 : keep.Value;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int CaughtTwoFramesDown(int value)
            {
                var keep = new Holder(value);
                Escape(keep);
                var valid = TryValidateTwice(s_missing);
                Churn();
                return valid ? -1 : keep.Value;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int AsyncFaultedByHelper(int value)
            {
                var keep = new Holder(value);
                Escape(keep);
                var task = ValidateAsync(s_missing);
                Churn();
                return task.IsFaulted && task.Exception!.InnerException is ArgumentNullException ? keep.Value : -1;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int EscapingIntoCatch(int value)
            {
                var keep = new Holder(value);
                Escape(keep);
                try
                {
                    Validate(s_missing);
                    return -1;
                }
                catch (ArgumentNullException)
                {
                    Churn();
                    return keep.Value;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static bool Matches(Holder holder, int value)
            {
                Churn();
                return holder.Value == value;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int EscapingIntoFilter(int value)
            {
                var keep = new Holder(value);
                Escape(keep);
                try
                {
                    Validate(s_missing);
                    return -1;
                }
                catch (ArgumentNullException) when (Matches(keep, value))
                {
                    return keep.Value;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int EscapingThroughFinally(int value)
            {
                var keep = new Holder(value);
                Escape(keep);
                var result = -1;
                try
                {
                    try
                    {
                        Validate(s_missing);
                    }
                    finally
                    {
                        Churn();
                        result = keep.Value;
                    }
                }
                catch (ArgumentNullException)
                {
                }
                return result;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int EscapingTwoFrames(int value)
            {
                var keep = new Holder(value);
                Escape(keep);
                try
                {
                    ValidateTwice(s_missing);
                    return -1;
                }
                catch (ArgumentNullException)
                {
                    Churn();
                    return keep.Value;
                }
            }

            private static int s_turns;

            // The suspension that is never resumed: awaiting it allocates the frame and returns to the caller, and the
            // task stays incomplete. Task.Yield resumed on desktop's thread pool while the caller churned, so a fast
            // continuation completed the task first and the desktop oracle itself returned -1 now and then.
            private static readonly TaskCompletionSource s_never = new();

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static async Task ThrowAfterSuspending()
            {
                await s_never.Task;
                throw new InvalidOperationException("after");
            }

            // No path returns normally: it suspends until it gives up by throwing.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static async Task SuspendUntilGivingUp()
            {
                while (true)
                {
                    await s_never.Task;
                    if (++s_turns > 2) throw new OperationCanceledException();
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static async Task SuspendUnderFinally()
            {
                try
                {
                    await s_never.Task;
                }
                finally
                {
                    s_turns++;
                }
            }

            // A runtime-async method returns to its caller when it first suspends, after the suspension allocated: the
            // caller holds what it holds across that return.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int AsyncThrowsAfterSuspending(int value)
            {
                var keep = new Holder(value);
                Escape(keep);
                var task = ThrowAfterSuspending();
                Churn();
                return task.IsCompleted ? -1 : keep.Value;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int AsyncNeverReturnsNormally(int value)
            {
                var keep = new Holder(value);
                Escape(keep);
                var task = SuspendUntilGivingUp();
                Churn();
                return task.IsCompleted ? -1 : keep.Value;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int AsyncSuspendsUnderFinally(int value)
            {
                var keep = new Holder(value);
                Escape(keep);
                var task = SuspendUnderFinally();
                Churn();
                return task.IsCompleted ? -1 : keep.Value;
            }

            // No exception: the helper collects nothing, and the holder is published at the next allocation.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int NormalPath(int value)
            {
                var keep = new Holder(value);
                Escape(keep);
                Validate(keep);
                Churn();
                return keep.Value;
            }

            public static int Run(int input)
            {
                s_missing = input > 1000 ? new Holder(input) : null;
                return CASE(input) == input ? input + 1 : 0;
            }
        }
        """;
}
