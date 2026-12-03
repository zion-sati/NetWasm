# System.Net.Http

`System.Net.Http` provides upstream .NET's `HttpClient`, `HttpRequestMessage`,
`HttpResponseMessage` and content types over WASI 0.3's `wasi:http`. It does not
add a JavaScript HTTP fallback.

`System.Net.Http` is part of NetWasm.App, the framework every `net10.0-netwasm`
project (and the deprecated `netwasm0.1`) references, so a project uses it with
no package reference. It is built from this directory into the NetWasm.App.Ref
and NetWasm.App.Runtime packs and keeps .NET's `System.Net.Http` assembly
identity.

## Outgoing requests

`HttpClient` sends requests through the host's `wasi:http` client. Wasmtime,
Spin, wasmCloud and NetWasm's Node.js and browser hosts provide it; a command
run with `wasmtime run` needs `-Shttp`.

## SocketsHttpHandler

`SocketsHttpHandler` is upstream's handler, running over the host's
`wasi:sockets` and, for `https`, `wasi:tls` through `SslStream`: connection
pooling, HTTP/1.1, HTTP/2 (over TLS without ALPN it speaks HTTP/1.1; cleartext
HTTP/2 needs `HttpVersionPolicy.RequestVersionExact`), proxies, authentication,
`ConnectCallback` and `PlaintextStreamFilter`. HTTP/3 is not available, since
WASI has no QUIC. NetWasm's Node.js host and Wasmtime provide both interfaces;
`wasmtime run` needs `-S inherit-network,allow-ip-name-lookup,tls`, and
Wasmtime trusts only its bundled public roots. A program that uses it does not
run on hosts without them (Spin, wasmCloud, Cloudflare Workers) or in a
browser, where `SocketsHttpHandler.IsSupported` is false. `HttpClientHandler`,
and so a plain `HttpClient`, stays on `wasi:http`.

## HTTP services

A project with `<OutputType>Component</OutputType>` and
`<NetWasmWorld>service</NetWasmWorld>` is a `wasi:http` service. Implement one method in the project's root namespace (or
in `NetWasmHttpServiceNamespace`):

```csharp
public static partial class ServiceExports
{
    public static async partial Task<HttpResponseMessage> Handle(HttpRequestMessage request)
    {
        var body = await request.Content!.ReadAsStringAsync();
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent($"{request.Method} {request.RequestUri!.PathAndQuery} [{body}]"),
        };
    }
}
```

The SDK generates the `wasi:http` handler that turns each request into an
`HttpRequestMessage`, calls `Handle`, and streams the `HttpResponseMessage`
back with its status, headers and content. An exception from `Handle` answers
with `wasi:http`'s internal error, which hosts send as a 500. `Handle` can use
`HttpClient` to call other services.

`dotnet publish` writes one component that `wasmtime serve -Sp3 -Scli`, Spin
and wasmCloud run unchanged. Node.js cannot serve WASI 0.3 HTTP components
yet.
