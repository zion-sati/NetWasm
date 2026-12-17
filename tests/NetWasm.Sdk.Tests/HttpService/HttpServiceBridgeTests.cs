// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Net;
using System.Net.Http;
using System.Runtime.InteropServices.WebAssembly;
using System.Text;
using NetWasm.Sdk.Tests.HttpService.Bridge.WasiHttp;
using Application = NetWasm.Sdk.Tests.HttpService.Bridge.ServiceExports;
using ServiceBridge = NetWasm.Sdk.Tests.HttpService.Bridge.WasiHttp.ServiceExports;

namespace NetWasm.Sdk.Tests.HttpService;

// The SDK's wasi:http bridge owns the request and the response it hands the application, as ASP.NET Core owns its
// requests: it disposes both once the host has the whole response, and at once when the handler throws or the response
// cannot be lowered. A request body nobody read is dropped then; Wasmtime keeps an instance for each request whose
// body is still open, so a service whose handler left its bodies unread stopped answering at its instance limit.
public sealed class HttpServiceBridgeTests : IDisposable
{
    private static readonly WitResult<WitUnit, WasiHttpTypesErrorCode> Delivered =
        WitResult<WitUnit, WasiHttpTypesErrorCode>.FromOk(default);

    public HttpServiceBridgeTests() => WasiHttpTypesImports.Reset();

    public void Dispose() => WasiHttpTypesImports.Reset();

    [Fact]
    public async Task ARequestTheHandlerLeftUnreadIsDisposedOnceTheResponseIsSent()
    {
        var body = new TrackedStream("unread"u8.ToArray());
        var content = new TrackedStream("accepted"u8.ToArray());
        HttpRequestMessage? seen = null;
        Application.Handler = request =>
        {
            seen = request;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Accepted) { Content = new StreamContent(content) });
        };

        var result = await ServiceBridge.Handle(Request(body));

        Assert.True(result.IsOk);
        Assert.Equal(202, result.Ok.Status);
        Assert.Equal(HttpMethod.Post, seen!.Method);
        Assert.Equal("http://localhost:8080/items?id=1", seen.RequestUri!.ToString());
        Assert.Equal("text/plain", seen.Content!.Headers.ContentType!.MediaType);
        Assert.False(body.Disposed);
        Assert.False(content.Disposed);

        WasiHttpTypesImports.Sent!.SetResult(Delivered);

        Assert.True(body.Disposed);
        Assert.True(content.Disposed);
    }

    // The response's content may stream from the request's: the host reads it after Handle has returned.
    [Fact]
    public async Task AnEchoStreamsTheRequestBodyIntoTheResponseBeforeEitherIsDisposed()
    {
        var body = new TrackedStream("echoed body"u8.ToArray());
        Application.Handler = request =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = request.Content });

        var result = await ServiceBridge.Handle(Request(body));
        using var sent = new MemoryStream();
        await WasiHttpTypesImports.Lowered!.Body!.CopyToAsync(sent, TestContext.Current.CancellationToken);

        Assert.True(result.IsOk);
        Assert.Equal("echoed body", Encoding.UTF8.GetString(sent.ToArray()));
        Assert.False(body.Disposed);

        WasiHttpTypesImports.Sent!.SetResult(Delivered);

        Assert.True(body.Disposed);
    }

    // However the host ends the response, the messages are released: delivered, failed with an error code, or the
    // future dropped.
    [Theory]
    [InlineData("delivered")]
    [InlineData("error")]
    [InlineData("dropped")]
    public async Task TheMessagesAreReleasedHoweverTheSendEnds(string end)
    {
        var body = new TrackedStream([]);
        var content = new TrackedStream("ok"u8.ToArray());
        Application.Handler = _ =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(content) });

        Assert.True((await ServiceBridge.Handle(Request(body))).IsOk);
        var sent = WasiHttpTypesImports.Sent!;
        switch (end)
        {
            case "delivered":
                sent.SetResult(Delivered);
                break;
            case "error":
                sent.SetResult(WitResult<WitUnit, WasiHttpTypesErrorCode>.FromError(
                    WasiHttpTypesErrorCode.InternalError(new WitOption<string>("connection reset"))));
                break;
            default:
                sent.SetException(new IOException("future dropped"));
                break;
        }

        Assert.True(body.Disposed);
        Assert.True(content.Disposed);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AHandlerThatThrowsHasItsRequestDisposedAtOnce(bool synchronously)
    {
        var body = new TrackedStream("never read"u8.ToArray());
        Application.Handler = synchronously
            ? _ => throw new InvalidOperationException("refused")
            : _ => Task.FromException<HttpResponseMessage>(new InvalidOperationException("refused"));

        var result = await ServiceBridge.Handle(Request(body));

        Assert.False(result.IsOk);
        Assert.Equal("refused", result.Error.Message);
        Assert.True(body.Disposed);
        Assert.Null(WasiHttpTypesImports.Lowered);
    }

    [Theory]
    [InlineData("header", "The response has a header wasi:http does not accept.")]
    [InlineData("status", "The response status code is not a valid HTTP status code.")]
    public async Task AResponseTheHostRefusesReleasesBothMessagesAtOnce(string refused, string message)
    {
        var body = new TrackedStream([]);
        var content = new TrackedStream("ok"u8.ToArray());
        WasiHttpTypesImports.RefusedHeader = refused == "header" ? "x-refused" : null;
        WasiHttpTypesImports.RefusesStatus = refused == "status";
        Application.Handler = _ =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(content) };
            response.Headers.Add("x-refused", "1");
            return Task.FromResult(response);
        };

        var result = await ServiceBridge.Handle(Request(body));

        Assert.False(result.IsOk);
        Assert.Equal(message, result.Error.Message);
        Assert.True(body.Disposed);
        Assert.True(content.Disposed);
        if (refused == "status")
        {
            Assert.True(WasiHttpTypesImports.Lowered!.Disposed);
        }
        else
        {
            Assert.Null(WasiHttpTypesImports.Lowered);
        }
    }

    private static Request Request(Stream body) =>
        new(new Method(MethodTag.Post, string.Empty), "/items?id=1", [("content-type", "text/plain"u8.ToArray())], body);

    private sealed class TrackedStream(byte[] bytes) : MemoryStream(bytes)
    {
        public bool Disposed { get; private set; }

        protected override void Dispose(bool disposing)
        {
            Disposed = true;
            base.Dispose(disposing);
        }
    }
}
