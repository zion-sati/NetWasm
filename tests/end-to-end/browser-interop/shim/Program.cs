// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Runtime.InteropServices.JavaScript;
using System.Threading.Tasks;

public static class Program
{
    private static readonly HttpClient Client = new();

    [JSExport("time")]
    public static double Time() => (DateTime.UtcNow - DateTime.UnixEpoch).TotalMilliseconds;

    [JSExport("unique")]
    public static string Unique() => Guid.NewGuid().ToString();

    [JSExport("wait")]
    public static async Task<bool> Wait(int milliseconds)
    {
        var watch = Stopwatch.StartNew();
        await Task.Delay(milliseconds);
        return watch.ElapsedMilliseconds >= milliseconds - 1;
    }

    [JSExport("write")]
    public static void Write(string line) => Console.WriteLine(line);

    [JSExport("send")]
    public static async Task<string> Send(string method, string url, string body)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), url);
        request.Headers.Add("x-ask", "why");
        if (body.Length != 0) request.Content = new StringContent(body);
        using var response = await Client.SendAsync(request);
        return $"{(int)response.StatusCode} {response.Headers.GetValues("x-reply").Single()} {await response.Content.ReadAsStringAsync()}";
    }

    [JSExport("refuse")]
    public static async Task<string> Refuse(string url)
    {
        try { return await Client.GetStringAsync(url); }
        catch (HttpRequestException) { return "refused"; }
    }

    // The package's files answer by promises, for which C# cannot wait here.
    [JSExport("read")]
    public static async Task<string> Read(string path)
    {
        try { return await File.ReadAllTextAsync(path); }
        catch (PlatformNotSupportedException) { return "refused"; }
    }
}
