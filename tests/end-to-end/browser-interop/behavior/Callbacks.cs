// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Runtime.InteropServices.JavaScript;
using System.Threading.Tasks;

// The delegates C# gives JavaScript, which it calls inside the import, later, or after the delegate ended.
public static class Callbacks
{
    [JSImport("listen", "behavior.host")] private static extern JSSubscription Listen(Func<string?, int?, string> callback);
    [JSImport("order", "behavior.host")] private static extern double[] Order(double[] values, Func<double, double, double> compare);
    [JSImport("keep", "behavior.host")] private static extern void Keep(bool fail, Action<JSObject?> callback, Action? none);
    [JSImport("keepLater", "behavior.host")] private static extern Task<int> KeepLater(Func<byte[]?, byte[]?> callback);
    [JSImportPromise("resolveOrReject", "behavior.host")] private static extern JSSubscription Lowered(int value, Action<int> resolve, Action reject);

    private static readonly TaskCompletionSource<string> s_heard = new();
    private static JSSubscription? s_subscription;

    [JSExport("listen")]
    public static void Listen() => s_subscription = Listen(static (text, number) =>
    {
        switch (text)
        {
            case null: throw new InvalidOperationException("heard nothing");
            case "done": s_heard.SetResult(text + " " + number); break;
            case "overflow": Crashes.Overflow(0); break;
        }
        return text + "/" + number;
    });

    [JSExport("stopListening")]
    public static void StopListening() => s_subscription!.Dispose();

    // What the callback heard, which the loop has to deliver.
    [JSExport("heard")]
    public static async Task<string> Heard() => "heard " + await s_heard.Task;

    [JSExport("ordered")]
    public static double[] Ordered(double[] values) => Order(values, static (left, right) => right - left);

    // JavaScript keeps the callbacks, or fails after it got them.
    [JSExport("keep")]
    public static string Keep(bool fail)
    {
        try
        {
            Keep(fail, static value => value?.SetProperty("kept", value.GetPropertyAsInt32("value") + 1), null);
            return "kept";
        }
        catch (JSException error)
        {
            return error.Message;
        }
    }

    [JSExport("keepLater")]
    public static Task<int> KeepLater() => KeepLater(static bytes => bytes is null ? null : [.. bytes, (byte)bytes.Length]);

    // The form a Task import is lowered to by hand.
    [JSExport("lowered")]
    public static async Task<string> Lowered(int value)
    {
        var source = new JSPromiseTaskSource<int>();
        source.SetSubscription(Lowered(value, source.Resolve, source.Reject));
        try
        {
            return "resolved " + await source.Task;
        }
        catch (JSException error)
        {
            return "rejected " + error.Message;
        }
    }
}
