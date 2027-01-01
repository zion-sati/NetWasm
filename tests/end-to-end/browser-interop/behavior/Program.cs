// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Loader;
using System.Threading;
using System.Threading.Tasks;

public static class Host
{
    [JSImport("resolve", "behavior.host")] public static extern Task<int> Resolve(int value);
    [JSImport("resolveValue", "behavior.host")] public static extern ValueTask<int> ResolveValue(int value);
    [JSImport("reject", "behavior.host")] public static extern Task<int> Reject(int value);
    [JSImport("never", "behavior.host")] public static extern Task<int> Never(int value);
    [JSImport("signal", "behavior.host")] public static extern Task Signal(int value);
    [JSImport("signalValue", "behavior.host")] public static extern ValueTask SignalValue(int value);
    [JSImport("text", "behavior.host")] public static extern Task<string?> Text(string? value);
    [JSImport("doubles", "behavior.host")] public static extern Task<double[]?> Doubles(int[] values);
    [JSImport("makeObject", "behavior.host")] public static extern ValueTask<JSObject?> MakeObject(int value);
    [JSImport("valueOf", "behavior.host")] public static extern int ValueOf(JSObject value);
    [JSImport("reenter", "behavior.host")] public static extern int Reenter(int depth);
    [JSImport("call", "behavior.host")] public static extern void Call(Action callback);
}

// Several methods for one JavaScript function. Each converts its own types.
public static class Overloads
{
    [JSImport("describe", "behavior.host")] private static extern string Describe(int value);
    [JSImport("describe", "behavior.host")] private static extern string DescribeAgain(int value);
    [JSImport("describe", "behavior.host")] private static extern string Describe(bool value);
    [JSImport("describe", "behavior.host")] private static extern string Describe(double value);
    [JSImport("describe", "behavior.host")] private static extern string Describe(string value);
    [JSImport("increment", "behavior.host")] private static extern int Increment(int value);
    [JSImport("increment", "behavior.host")] private static extern double Increment(double value);
    [JSImport("increment", "behavior.host")] private static extern Task<int> IncrementLater(int value);
    [JSImport("increment", "behavior.host")] private static extern Task<double> IncrementLater(double value);
    [JSImport("apply", "behavior.host")] private static extern double Apply(Func<double, double> callback);
    [JSImport("apply", "behavior.host")] private static extern string Apply(Func<double, string> callback);
    [JSImport("globalThis.Math.max")] private static extern double Max(double left, double right);
    [JSImport("subtract", "behavior.host")] private static extern double Subtract(double left, double right);

    // The host's own function, which the module calls without a conversion.
    [DllImport("behavior.host", EntryPoint = "subtract"), WasmImportLinkage]
    private static extern int SubtractUnchanged(int left, int right);

    private static class Holder<T>
    {
        public static string Describe(double value) => typeof(T) == typeof(int) ? DescribeAgain((int)value) : Overloads.Describe(value);
    }

    [JSExport("overloads")]
    public static string Results() => string.Join("; ",
        Describe(1), DescribeAgain(2), Describe(true), Describe(1.5), Describe("text"), LibraryHost.Describe(3),
        Holder<int>.Describe(4.5), Holder<string>.Describe(4.5),
        Increment(1), Increment(1.25),
        Apply(static value => value * 2), Apply(static value => "applied " + value),
        Max(1.5, 0.5), LibraryHost.Max(3, 4),
        Subtract(1.5, 0.25), SubtractUnchanged(5, 7));

    [JSExport("overloadsLater")]
    public static async Task<double> ResultsLater() => await IncrementLater(1) * 100 + await IncrementLater(1.25);
}

public static class Crashes
{
    private static bool s_cleaning;

    // Deeper than any engine's call stack. The engine stops it without running the finally block.
    [JSExport("overflow")]
    public static int Overflow(int value)
    {
        s_cleaning = true;
        try
        {
            return Descend(value);
        }
        finally
        {
            s_cleaning = false;
        }
    }

    private static int Descend(int value) => value < 0 ? 0 : Descend(value + 1) + value % 7;

    // A call to a function that does not exist, which the engine stops. A read past the end of memory would do as
    // well, but it takes the whole page down in Playwright's Chromium on some systems.
    [JSExport("trap")]
    public static unsafe int Trap(int function) => ((delegate*<int>)(nint)function)();

    [JSExport("exit")]
    public static void Exit(int code) => Environment.Exit(code);

    [JSExport("watchExit")]
    public static void WatchExit()
    {
        AppDomain.CurrentDomain.ProcessExit += static (_, _) => Console.Error.WriteLine("exiting " + Environment.ExitCode);
        AssemblyLoadContext.Default.Unloading += static _ => Console.Error.WriteLine("unloading");
    }

    [JSExport("failFast")]
    public static void FailFast() => Environment.FailFast("behavior fail fast");

    [JSExport("throwing")]
    public static int Throwing(int value) => throw new InvalidOperationException("thrown " + value);

    [JSExport("callbackOverflow")]
    public static void CallbackOverflow() => Host.Call(static () => Overflow(0));

    [JSExport("callbackThrow")]
    public static string CallbackThrow()
    {
        try
        {
            Host.Call(static () => throw new InvalidOperationException("from the callback"));
            return "returned";
        }
        catch (Exception error)
        {
            return error.GetType() == typeof(JSException) ? "JSException" : "another exception";
        }
    }

    [JSExport("exitLater")]
    public static async Task ExitLater(int code) => Environment.Exit(await Host.Resolve(code) - 10);

    // The program ends while the async export's own try is open.
    [JSExport("exitBeforeAwait")]
    public static async Task ExitBeforeAwait(int code)
    {
        try
        {
            Environment.Exit(code);
            await Host.Resolve(1);
        }
        finally
        {
            Console.Error.WriteLine("went on");
        }
    }

    [JSExport("callbackExit")]
    public static void CallbackExit(int code) => Host.Call(() => Environment.Exit(code));

    [JSExport("finalizerThrow")]
    public static void FinalizerThrow()
    {
        ThrowingFinalizer.Drop();
        try
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }
        catch (InvalidOperationException)
        {
            Console.Error.WriteLine("caught");
        }
        Console.Error.WriteLine("went on");
    }

    // Its finalizer runs as the export returns.
    [JSExport("finalizerThrowAtReturn")]
    public static int FinalizerThrowAtReturn()
    {
        ThrowingFinalizer.Drop();
        GC.Collect();
        return 1;
    }

    [JSExport("finalizerThrowLater")]
    public static async Task FinalizerThrowLater()
    {
        await Host.Resolve(1);
        FinalizerThrow();
    }

    [JSExport("finalizerThrowBeforeAwait")]
    public static async Task FinalizerThrowBeforeAwait()
    {
        FinalizerThrow();
        await Host.Resolve(1);
    }

    [JSExport("callbackFinalizerThrow")]
    public static void CallbackFinalizerThrow() => Host.Call(FinalizerThrow);

    // The callback is called through its native address, as C code calls it.
    [JSExport("nativeCallbackThrow")]
    public static unsafe void NativeCallbackThrow()
    {
        delegate* unmanaged<int, int> callback = &NativeCallback;
        try
        {
            callback(1);
        }
        catch (InvalidOperationException)
        {
            Console.Error.WriteLine("caught");
        }
        Console.Error.WriteLine("went on");
    }

    [UnmanagedCallersOnly]
    private static int NativeCallback(int value) => throw new InvalidOperationException("from a native callback");

    [JSExport("overflowLater")]
    public static async Task<int> OverflowLater(int value) => Overflow(await Host.Resolve(value));

    [JSExport("twice")]
    public static int Twice(int value) => value * 2;
}

// What C# gets from the WASI functions of the app's own.
public static class OwnFunctions
{
    [JSExport("time")]
    public static double Time() => (DateTime.UtcNow - DateTime.UnixEpoch).TotalMilliseconds;

    [JSExport("unique")]
    public static string Unique() => Guid.NewGuid().ToString();

    // The time, a GUID, and the first numbers of a generator that System.Random seeds itself.
    [JSExport("unrepeatable")]
    public static string Unrepeatable()
    {
        var random = new Random();
        return $"{DateTime.UtcNow:O} {Guid.NewGuid()} {random.Next()} {random.NextDouble():R}";
    }
}

public static class Timers
{
    [JSExport("delayed")]
    public static async Task<int> Delayed(int value)
    {
        await Task.Delay(20);
        return value + 1;
    }

    // Two timers, of which the later one is due first, and a cancelled one. The first waits long enough to be the last one due
    // on a slow machine too.
    [JSExport("timerOrder")]
    public static async Task<string> TimerOrder()
    {
        var order = "";
        async Task After(int milliseconds)
        {
            await Task.Delay(milliseconds);
            order += milliseconds + " ";
        }

        using var cancellation = new CancellationTokenSource();
        var never = Task.Delay(TimeSpan.FromDays(30), cancellation.Token);
        var late = After(1000);
        await After(10);
        cancellation.Cancel();
        await late;
        try
        {
            await never;
        }
        catch (OperationCanceledException)
        {
            order += "cancelled";
        }

        return order;
    }

    [JSExport("sleep")]
    public static string Sleep()
    {
        try
        {
            Thread.Sleep(1);
            return "slept";
        }
        catch (PlatformNotSupportedException)
        {
            return "refused";
        }
    }
}

public static class Asynchronous
{
    [JSExport("roundTripTask")]
    public static async Task<int> RoundTripTask(int value) => await Host.Resolve(value) + 1;

    [JSExport("roundTripValueTask")]
    public static async ValueTask<int> RoundTripValueTask(int value) => await Host.ResolveValue(value) + 2;

    [JSExport("observeRejection")]
    public static async Task<string> ObserveRejection(int value)
    {
        try
        {
            return "returned " + await Host.Reject(value);
        }
        catch (JSException error)
        {
            return error.Message;
        }
    }

    [JSExport("immediate")]
    public static ValueTask<int> Immediate(int value) => new(value + 4);

    [JSExport("signalTask")]
    public static async Task SignalTask(int value) => await Host.Signal(value);

    [JSExport("signalValueTask")]
    public static async ValueTask SignalValueTask(int value) => await Host.SignalValue(value);

    [JSExport("textLater")]
    public static async Task<string?> TextLater(string? value) => await Host.Text(value);

    [JSExport("scaledLater")]
    public static async ValueTask<double[]?> ScaledLater(int[] values) => await Host.Doubles(values);

    [JSExport("objectLater")]
    public static async Task<JSObject?> ObjectLater(int value) => await Host.MakeObject(value);

    [JSExport("fault")]
    public static Task<int> Fault(int value) =>
        Task.FromException<int>(new InvalidOperationException("faulted " + value));

    [JSExport("cancel")]
    public static Task<int> Cancel()
    {
        var completion = new TaskCompletionSource<int>();
        completion.SetCanceled();
        return completion.Task;
    }

    [JSExport("waitForever")]
    public static async Task<int> WaitForever(int value) => await Host.Never(value);

    [JSExport("holdForever")]
    public static async Task<int> HoldForever(JSObject value) => await Host.Never(1) + Host.ValueOf(value);
}

// An object whose finalizer lets an exception escape.
internal sealed class ThrowingFinalizer
{
    ~ThrowingFinalizer() => throw new InvalidOperationException("from a finalizer");

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Drop() => _ = new ThrowingFinalizer();
}

public static class Objects
{
    [JSExport("echo")]
    public static JSObject? Echo(JSObject? value) => value;

    [JSExport("read")]
    public static int Read(JSObject value)
    {
        using (value)
        {
            return Host.ValueOf(value);
        }
    }

    // One more than its nested call returned, or -1 once a nested call was refused.
    [JSExport("nest")]
    public static int Nest(int depth)
    {
        if (depth == 0)
        {
            return 1;
        }
        try
        {
            var inner = Host.Reenter(depth - 1);
            return inner < 0 ? inner : inner + 1;
        }
        catch (JSException)
        {
            return -1;
        }
    }
}
