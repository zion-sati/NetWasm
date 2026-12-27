// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

// What the SDK's wasi:http service bridge (src/NetWasm.Sdk/Sdk/HttpServiceExports.cs.template) calls of the generated
// wasi:http bindings and of NetWasm's canonical ABI types, in memory: a request is its method, URI, headers and body,
// and a lowered response keeps what it was given and is read when a test says so. A test sets the application's handler
// (ServiceExports.Handler) and the request; the fakes record what the bridge gave them.

// The bridge calls WitResult's and WitOption's static factories on the closed types, as it does on CoreLib's.
#pragma warning disable CA1000
namespace System.Runtime.InteropServices.WebAssembly
{
    public readonly struct WitUnit;

    public readonly struct WitOption<T>
    {
        public WitOption(T value)
        {
            HasValue = true;
            Value = value;
        }

        public static WitOption<T> None => default;

        public bool HasValue { get; }

        public T Value { get; }
    }

    public readonly struct WitResult<TOk, TError>
    {
        private WitResult(bool isOk, TOk ok, TError error)
        {
            IsOk = isOk;
            Ok = ok;
            Error = error;
        }

        public bool IsOk { get; }

        public TOk Ok { get; }

        public TError Error { get; }

        public static WitResult<TOk, TError> FromOk(TOk ok) => new(true, ok, default!);

        public static WitResult<TOk, TError> FromError(TError error) => new(false, default!, error);
    }
}
#pragma warning restore CA1000

namespace NetWasm.Sdk.Tests.HttpService.Bridge
{
    using System.Net.Http;

    public static partial class ServiceExports
    {
        internal static Func<HttpRequestMessage, Task<HttpResponseMessage>> Handler { get; set; } =
            static _ => throw new InvalidOperationException("No handler set.");

        public static partial Task<HttpResponseMessage> Handle(HttpRequestMessage request) => Handler(request);
    }
}

namespace NetWasm.Sdk.Tests.HttpService.Bridge.WasiHttp
{
    using System.Runtime.InteropServices.WebAssembly;

    internal enum MethodTag
    {
        Get,
        Head,
        Post,
        Put,
        Delete,
        Connect,
        Options,
        Trace,
        Patch,
        Other,
    }

    internal readonly record struct Method(MethodTag Tag, string OtherValue);

    internal enum SchemeTag
    {
        HTTP,
        HTTPS,
        Other,
    }

    internal readonly record struct Scheme(SchemeTag Tag, string OtherValue);

    internal sealed class WasiHttpTypesErrorCode(string? message)
    {
        public string? Message { get; } = message;

        public static WasiHttpTypesErrorCode InternalError(WitOption<string> message) =>
            new(message.HasValue ? message.Value : null);
    }

    internal sealed class Fields((string Name, byte[] Value)[] entries) : IDisposable
    {
        public (string Name, byte[] Value)[] Entries { get; } = entries;

        public void Dispose()
        {
        }
    }

    internal sealed class HeaderError;

    // The incoming request: its body is a stream the test can tell was disposed.
    internal sealed class Request(Method method, string path, (string, byte[])[] headers, Stream body)
    {
        public Method Method { get; } = method;

        public string Path { get; } = path;

        public (string, byte[])[] Headers { get; } = headers;

        public Stream Body { get; } = body;
    }

    internal sealed class Response(Fields headers, Stream? body) : IDisposable
    {
        public Fields Headers { get; } = headers;

        public Stream? Body { get; } = body;

        public ushort Status { get; set; } = 200;

        public bool Disposed { get; private set; }

        public void Dispose() => Disposed = true;
    }

    internal static class WasiHttpTypesImports
    {
        // The last response the bridge lowered, and its trailers.
        internal static Response? Lowered { get; private set; }

        internal static Task<WitResult<WitOption<Fields>, WasiHttpTypesErrorCode>>? Trailers { get; private set; }

        // Header names the host refuses, and whether it refuses every status code.
        internal static string? RefusedHeader { get; set; }

        internal static bool RefusesStatus { get; set; }

        internal static void Reset()
        {
            Lowered = null;
            Trailers = null;
            RefusedHeader = null;
            RefusesStatus = false;
        }

        internal static Method GetMethod(Request request) => request.Method;

        internal static WitOption<Scheme> GetScheme(Request request) => new(new Scheme(SchemeTag.HTTP, string.Empty));

        internal static WitOption<string> GetAuthority(Request request) => new("localhost:8080");

        internal static WitOption<string> GetPathWithQuery(Request request) => new(request.Path);

        internal static Fields RequestGetHeaders(Request request) => new(request.Headers);

        internal static (string, byte[])[] CopyAll(Fields fields) => fields.Entries;

        internal static (Stream, Task<WitResult<WitOption<Fields>, WasiHttpTypesErrorCode>>) RequestConsumeBody(
            Request request, Task<WitResult<WitUnit, WasiHttpTypesErrorCode>> result) =>
            (request.Body, Task.FromResult(WitResult<WitOption<Fields>, WasiHttpTypesErrorCode>.FromOk(WitOption<Fields>.None)));

        internal static WitResult<Fields, HeaderError> FromList((string, byte[])[] entries) =>
            Array.Exists(entries, entry => entry.Item1 == RefusedHeader)
                ? WitResult<Fields, HeaderError>.FromError(new HeaderError())
                : WitResult<Fields, HeaderError>.FromOk(new Fields(entries));

        internal static (Response, Task<WitResult<WitUnit, WasiHttpTypesErrorCode>>) ResponseNew(
            Fields headers, WitOption<Stream> contents, Task<WitResult<WitOption<Fields>, WasiHttpTypesErrorCode>> trailers)
        {
            Lowered = new Response(headers, contents.HasValue ? contents.Value : null);
            Trailers = trailers;

            // As Wasmtime does: the response is with the client while its body is still read.
            return (Lowered, Task.FromResult(WitResult<WitUnit, WasiHttpTypesErrorCode>.FromOk(default)));
        }

        internal static WitResult<WitUnit, WitUnit> SetStatusCode(Response response, ushort status)
        {
            if (RefusesStatus)
            {
                return WitResult<WitUnit, WitUnit>.FromError(default);
            }

            response.Status = status;
            return WitResult<WitUnit, WitUnit>.FromOk(default);
        }
    }

    internal static partial class ServiceExports
    {
        public static partial Task<WitResult<Response, WasiHttpTypesErrorCode>> Handle(Request request);
    }
}
