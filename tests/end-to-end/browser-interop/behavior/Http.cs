// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

#if HOST_BEHAVIOR_SERVICES
using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Runtime.InteropServices.JavaScript;
using System.Threading;
using System.Threading.Tasks;

public static class Http
{
    private static readonly HttpClient Client = new();

    [JSExport("sendRequest")]
    public static async Task<string> Send(string method, string url, string body)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), url);
        request.Headers.Add("x-ask", "why");
        if (body.Length != 0) request.Content = new StringContent(body);
        using var response = await Client.SendAsync(request);
        return $"{(int)response.StatusCode} {response.Headers.GetValues("x-method").Single()} "
            + $"{response.Headers.GetValues("x-reply").Single()} {await response.Content.ReadAsStringAsync()}";
    }

    // Reads the start of a body whose rest the server sends only after the second request.
    [JSExport("readParts")]
    public static async Task<string> ReadParts(string parts, string next)
    {
        using var response = await Client.GetAsync(parts, HttpCompletionOption.ResponseHeadersRead);
        await using var body = await response.Content.ReadAsStreamAsync();
        // The server sent 8192 bytes, but WebKit sometimes gives the last of them only when more arrive.
        var first = new byte[4096];
        await body.ReadExactlyAsync(first);
        (await Client.GetAsync(next)).Dispose();
        using var rest = new MemoryStream();
        await body.CopyToAsync(rest);
        return $"{first.Count(value => value == 1)} {rest.ToArray().Count(value => value == 2)} {rest.Length}";
    }

    [JSExport("cancelRequest")]
    public static async Task<string> Cancel(string hanging, string started, string ended)
    {
        using var cancellation = new CancellationTokenSource();
        var request = Client.GetAsync(hanging, cancellation.Token);
        await Client.GetStringAsync(started);
        cancellation.Cancel();
        try
        {
            await request;
            return "answered";
        }
        catch (OperationCanceledException)
        {
            return $"canceled {await Client.GetStringAsync(ended)}";
        }
    }

    // The headers arrive, and the rest of the body never does.
    [JSExport("cancelBody")]
    public static async Task<string> CancelBody(string stalling, string ended)
    {
        using var cancellation = new CancellationTokenSource();
        using var response = await Client.GetAsync(stalling, HttpCompletionOption.ResponseHeadersRead);
        await using var body = await response.Content.ReadAsStreamAsync();
        var buffer = new byte[16];
        var first = await body.ReadAsync(buffer);
        var pending = body.ReadAsync(buffer, cancellation.Token).AsTask();
        cancellation.Cancel();
        try
        {
            await pending;
            return "read";
        }
        catch (OperationCanceledException canceled)
        {
            return $"{first} {canceled.CancellationToken == cancellation.Token} {await Client.GetStringAsync(ended)}";
        }
    }

    [JSExport("timeOutRequest")]
    public static async Task<string> TimeOut(string hanging, string reached, string ended)
    {
        using var client = new HttpClient { Timeout = TimeSpan.FromMilliseconds(300) };
        try
        {
            return await client.GetStringAsync(hanging);
        }
        catch (TaskCanceledException canceled)
        {
            // A busy browser may not have sent it by then, and the server has nothing to see the end of.
            var sent = await Client.GetStringAsync(reached) == "true";
            return $"{canceled.InnerException?.GetType().Name} {(sent ? await Client.GetStringAsync(ended) : "ended")}";
        }
    }

    [JSExport("failRequest")]
    public static async Task<string> Fail(string url)
    {
        try
        {
            return await Client.GetStringAsync(url);
        }
        catch (Exception exception)
        {
            return exception.GetType().Name;
        }
    }
}
#endif
