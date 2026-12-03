// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Diagnostics;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;

namespace NetWasm.Compiler;

// Waits for a program a test runs (a compiled module under node, a component under wasmtime, a tool) to exit, and kills
// it after a limit: a miscompile that never finishes (a loop whose exit a structure dropped) fails its test, naming the
// run and the test case, instead of holding the lane. The limit is ten minutes, the corpus oracle's per-process bound,
// far above any program the tests run (those take seconds); NETWASM_TEST_EXECUTION_TIMEOUT_SECONDS raises or lowers it
// for a slow machine, and a test may set its own for what it starts (Scope).
internal static class ProcessExits
{
    public const string LimitVariable = "NETWASM_TEST_EXECUTION_TIMEOUT_SECONDS";

    private static readonly TimeSpan DefaultLimit = TimeSpan.FromMinutes(10);
    private static readonly AsyncLocal<TimeSpan?> ScopedLimit = new();

    public static TimeSpan Limit => ScopedLimit.Value ?? Configured(Environment.GetEnvironmentVariable(LimitVariable));

    // The limit the environment variable gives, or the default where it is unset.
    public static TimeSpan Configured(string? seconds)
    {
        if (string.IsNullOrWhiteSpace(seconds)) return DefaultLimit;
        return int.TryParse(seconds, NumberStyles.None, CultureInfo.InvariantCulture, out var value) && value > 0
            ? TimeSpan.FromSeconds(value)
            : throw new InvalidOperationException($"{LimitVariable} must be a positive whole number of seconds, not '{seconds}'.");
    }

    // The limit for what the calling test starts until the scope is disposed.
    public static IDisposable Scope(TimeSpan limit)
    {
        var previous = ScopedLimit.Value;
        ScopedLimit.Value = limit;
        return new Restore(previous);
    }

    public static async Task WithinLimit(Process process, string what)
    {
        ArgumentNullException.ThrowIfNull(process);
        var limit = Limit;
        using var cancellation = new CancellationTokenSource(limit);
        try
        {
            await process.WaitForExitAsync(cancellation.Token);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            throw Stopped(process, what, limit);
        }
    }

    public static void Wait(Process process, string what)
    {
        ArgumentNullException.ThrowIfNull(process);
        var limit = Limit;
        if (!process.WaitForExit(limit)) throw Stopped(process, what, limit);
        // The redirected streams are read to their end before the exit code is.
        process.WaitForExit();
    }

    private static TimeoutException Stopped(Process process, string what, TimeSpan limit)
    {
        process.Kill(entireProcessTree: true);
        // Killing is asynchronous; the process is gone before its test goes on.
        process.WaitForExit(TimeSpan.FromSeconds(30));
        var test = Xunit.TestContext.Current.Test?.TestDisplayName ?? "no test";
        return new TimeoutException(
            $"{what} ran for more than {limit} and was stopped ({test}); {LimitVariable} sets the limit in seconds.");
    }

    private sealed class Restore(TimeSpan? previous) : IDisposable
    {
        public void Dispose() => ScopedLimit.Value = previous;
    }
}
