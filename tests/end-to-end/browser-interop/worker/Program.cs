// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using System.Runtime.InteropServices.JavaScript;
using System.Threading.Tasks;
using NetWasm.Splitting;

public static class WorkerExports
{
    private static int _counter;

    [JSImport("report", "app.host")]
    private static extern void Report(int value);

    // Nothing calls this, so trimming removes it and its module is left out.
    [JSImport("optionalFeature", "app.optional")]
    internal static extern string OptionalFeature();

    [JSExport("readFile")]
    public static string ReadFile(string path) => File.Exists(path) ? File.ReadAllText(path) : "none";

    // Writes a file of 3 MB, reads from its middle, cuts it and adds to it.
    [JSExport("editFile")]
    public static string EditFile(string path)
    {
        var bytes = new byte[3_000_000];
        for (var index = 0; index < bytes.Length; index++) bytes[index] = (byte)(index * 31);
        var part = new byte[100_000];
        long written, cut;
        bool same;
        using (var file = new FileStream(path, FileMode.Create, FileAccess.ReadWrite, FileShare.None, 65536))
        {
            for (var at = 0; at < bytes.Length; at += 50_000) file.Write(bytes, at, 50_000);
            written = file.Length;
            file.Position = 1_234_567;
            file.ReadExactly(part);
            same = part.AsSpan().SequenceEqual(bytes.AsSpan(1_234_567, part.Length));
            file.SetLength(2_000_000);
            cut = file.Length;
        }

        File.AppendAllText(path, "end");
        using var end = File.OpenRead(path);
        end.Position = cut;
        return $"{written} {same} {cut} {end.Length} {end.ReadByte() == 'e'}";
    }

    [JSExport("objectCell")]
    public static Task<string> ObjectCell(string cell, bool displace) => InteropCells.Run(cell, displace);

    [JSExport("failedImport")]
    public static Task<string> FailedImport(string cell) => InteropCells.Fail(cell);

    [JSExport("failureExtra")]
    public static Task<string> FailureExtra(string cell) => InteropCells.Extra(cell);

    [JSExport("failingExport")]
    public static Task<int> FailingExport(string kind) => InteropCells.FailingExport(kind);

    [JSExport("failingSyncExport")]
    public static int FailingSyncExport(string kind) => InteropCells.FailingSyncExport(kind);

    [JSExport("add")]
    public static int Add(int value) => _counter += value;

    // Code splitting in a worker: a split build fetches the reports piece on first use, an unsplit one runs the same
    // code in place (run-browser.mjs counts the fetches; CI runs both).
    [JSExport("isSplit")]
    public static bool IsSplit() => LazyModule.IsSplit;

    [JSExport("openReports")]
    public static Task<string> OpenReports(int input) => Slice.OpenReports(input);

    [JSExport("task")]
    public static async Task<int> TaskResult(int value)
    {
        var survivor = new byte[4096];
        survivor[0] = (byte)value;
        survivor[^1] = (byte)(value + 1);
        await Task.Yield();
        var collections = GC.CollectionCount(0);
        GC.Collect();
        if (GC.CollectionCount(0) <= collections || survivor[0] != (byte)value
            || survivor[^1] != (byte)(value + 1))
        {
            throw new InvalidOperationException("Worker GC survivor contract failed.");
        }
        Report(value);
        return value + 1;
    }

    [JSExport("valueTask")]
    public static async ValueTask<int> ValueTaskResult(int value)
    {
        await Task.Yield();
        return value + 2;
    }

    [JSExport("fail")]
    public static async Task<int> Fail()
    {
        await Task.Yield();
        throw new FormatException("worker-probe");
    }

    [JSExport("failTask")]
    public static async Task FailTask(int messageKind)
    {
        await Task.Yield();
        throw new FormatException(Message(messageKind));
    }

    [JSExport("failValueTask")]
    public static async ValueTask FailValueTask(int messageKind)
    {
        await Task.Yield();
        throw new FormatException(Message(messageKind));
    }

    [JSExport("failValueTaskResult")]
    public static async ValueTask<int> FailValueTaskResult(int messageKind)
    {
        await Task.Yield();
        throw new FormatException(Message(messageKind));
    }

    // An Exception given no message keeps none, as on desktop .NET.
    [JSExport("failWithoutMessage")]
    public static async Task FailWithoutMessage()
    {
        await Task.Yield();
        throw new Exception(null);
    }

    // The message a FormatException keeps when given none: its type's default, as on desktop .NET.
    [JSExport("defaultFormatMessage")]
    public static string DefaultFormatMessage() => new FormatException(null).Message;

    private static string? Message(int kind) => kind switch
    {
        0 => "",
        1 => "Unicode Ω 😀",
        2 => "call-specific",
        3 => "first instance",
        4 => "second instance",
        _ => null,
    };

    [JSExport("pending")]
    public static Task<int> Pending() => new TaskCompletionSource<int>().Task;

    private static TaskCompletionSource<int>? _gate;
    private static bool _stop;

    // Issue #126: page code stops a running job by calling another export,
    // and the job returns how far it got.
    [JSExport("countUntilStopped")]
    public static async Task<int> CountUntilStopped()
    {
        _stop = false;
        var count = 0;
        while (!_stop)
        {
            count++;
            await Task.Delay(1);
        }
        return count;
    }

    [JSExport("stop")]
    public static void Stop() => _stop = true;

    // Issue #126: a call runs while another awaits, as on the page; serialized
    // calls would leave this waiting for a release that never starts.
    [JSExport("waitForRelease")]
    public static async Task<int> WaitForRelease()
    {
        _gate = new TaskCompletionSource<int>();
        return await _gate.Task + 1;
    }

    [JSExport("release")]
    public static void Release(int value) => _gate!.SetResult(value);

    // Issue #127: an async export settles with what a synchronous one returns.
    [JSExport("describe")]
    public static async Task<string> Describe(string name)
    {
        await Task.Yield();
        return "worker:" + name;
    }

    [JSExport("halves")]
    public static async ValueTask<double[]> Halves(int[] values)
    {
        await Task.Yield();
        var halves = new double[values.Length];
        for (var index = 0; index < values.Length; index++) halves[index] = values[index] / 2.0;
        return halves;
    }
}
