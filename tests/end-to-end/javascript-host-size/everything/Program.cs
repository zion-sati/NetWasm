// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using System.Net.Http;
using System.Runtime.InteropServices.JavaScript;
using System.Security.Cryptography;
using System.Threading.Tasks;

// One use of each part of the host: every kind of argument and result, callbacks, subscriptions, timers, clocks, random
// numbers, console output, files and HTTP.
public static class Host
{
    [JSImport("numbers", "size.host")] public static extern double Numbers(int a, long b, float c, double d, bool e, char f);
    [JSImport("text", "size.host")] public static extern string? Text(string? value);
    [JSImport("bytes", "size.host")] public static extern byte[]? Bytes(byte[]? value);
    [JSImport("doubles", "size.host")] public static extern double[]? Doubles(int[] value);
    [JSImport("same", "size.host")] public static extern JSObject? Same(JSObject? value);
    [JSImport("call", "size.host")] public static extern void Call(Action<int> callback);
    [JSImport("listen", "size.host")] public static extern JSSubscription Listen(Action<string> callback);
    [JSImport("later", "size.host")] public static extern Task<string?> Later(string? value);
    [JSImport("doublesLater", "size.host")] public static extern ValueTask<double[]?> DoublesLater(int[] value);
}

public static class Exports
{
    [JSExport("run")]
    public static async Task<string> Run(string address)
    {
        var count = 0;
        Host.Call(value => count += value);
        using (Host.Listen(text => count += text.Length))
        {
            await Task.Delay(1);
        }
        count += (int)Host.Numbers(1, 2, 3, 4, true, 'a') + Host.Text("text")!.Length + Host.Bytes([1, 2])!.Length +
            Host.Doubles([1, 2])!.Length + (await Host.Later("later"))!.Length + (await Host.DoublesLater([1]))!.Length;
        Console.WriteLine(count);
        Console.Error.WriteLine(DateTime.UtcNow.Year > 2000 && RandomNumberGenerator.GetBytes(4).Length == 4);
        if (address.Length > 0)
        {
            using var client = new HttpClient();
            count += (await client.GetStringAsync(address)).Length;
        }
        if (File.Exists("/data/input.txt"))
        {
            count += File.ReadAllText("/data/input.txt").Length;
        }
        return count.ToString();
    }

    [JSExport("same")]
    public static JSObject? Same(JSObject? value) => Host.Same(value);

    [JSExport("bytes")]
    public static byte[]? Bytes(byte[]? value) => Host.Bytes(value);

    [JSExport("doublesLater")]
    public static async ValueTask<double[]?> DoublesLater(int[] value) => await Host.DoublesLater(value);
}
