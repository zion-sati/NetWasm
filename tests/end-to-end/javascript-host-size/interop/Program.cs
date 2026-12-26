// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Runtime.InteropServices.JavaScript;
using System.Threading.Tasks;

// Twenty imports of the types page and server code use most, and one asynchronous export that calls them all.
public static class Host
{
    [JSImport("method", "size.host")] public static extern string Method(JSObject request);
    [JSImport("url", "size.host")] public static extern string Url(JSObject request);
    [JSImport("path", "size.host")] public static extern string Path(JSObject request);
    [JSImport("query", "size.host")] public static extern string? Query(JSObject request, string name);
    [JSImport("header", "size.host")] public static extern string? Header(JSObject request, string name);
    [JSImport("bodyText", "size.host")] public static extern Task<string> BodyText(JSObject request);
    [JSImport("bodyObject", "size.host")] public static extern Task<JSObject> BodyObject(JSObject request);
    [JSImport("take", "size.host")] public static extern byte[] Take(JSObject body);
    [JSImport("text", "size.host")] public static extern JSObject Text(string body, int status);
    [JSImport("bytes", "size.host")] public static extern JSObject Bytes(byte[] body, int status);
    [JSImport("setHeader", "size.host")] public static extern void SetHeader(JSObject response, string name, string value);
    [JSImport("read", "size.host")] public static extern Task<string?> Read(string key);
    [JSImport("write", "size.host")] public static extern Task Write(string key, string value, double seconds);
    [JSImport("remove", "size.host")] public static extern Task Remove(string key);
    [JSImport("setting", "size.host")] public static extern string? Setting(string name);
    [JSImport("isEmpty", "size.host")] public static extern bool IsEmpty(JSObject? value);
    [JSImport("now", "size.host")] public static extern double Now();
    [JSImport("sum", "size.host")] public static extern int Sum(int[] values);
    [JSImport("begin", "size.host")] public static extern JSObject? Begin(JSObject request);
    [JSImport("end", "size.host")] public static extern void End(JSObject? operation, string? error);
}

public static class Exports
{
    [JSExport("run")]
    public static async Task<JSObject> Run(JSObject request)
    {
        var operation = Host.Begin(request);
        string? failure = null;
        try
        {
            if (Host.Method(request) == "POST")
            {
                var body = Host.Take(await Host.BodyObject(request));
                Array.Reverse(body);
                return Host.Bytes(body, 200);
            }
            var key = Host.Query(request, "key") ?? Host.Header(request, "key") ?? Host.Setting("key") ?? "none";
            await Host.Write(key, await Host.BodyText(request), Host.Now());
            var value = await Host.Read(key);
            await Host.Remove(key);
            var response = Host.Text(Host.Path(request) + value + Host.Sum([1, 2, 3]), Host.IsEmpty(operation) ? 204 : 200);
            Host.SetHeader(response, "url", Host.Url(request));
            return response;
        }
        catch (Exception error)
        {
            failure = error.Message;
            throw;
        }
        finally
        {
            Host.End(operation, failure);
        }
    }
}
