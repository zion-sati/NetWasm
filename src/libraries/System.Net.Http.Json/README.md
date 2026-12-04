# System.Net.Http.Json

`System.Net.Http.Json` is metadata-first. Use source-generated `JsonTypeInfo<T>`
or `JsonSerializerContext` metadata; reflection-based convenience overloads are
intentionally outside NetWasm's profile.

It uses the existing WASI HTTP response stream and the incremental
`System.Text.Json` reader. It accepts absent or UTF-8 `Content-Type` charsets
and rejects unsupported response encodings.

`System.Net.Http.Json` is part of NetWasm.App, the framework every
`net10.0-netwasm` project (and the deprecated `netwasm0.1`) references, so a
project uses it with no package reference. It is built from this directory into
the NetWasm.App.Ref and NetWasm.App.Runtime packs and keeps .NET's
`System.Net.Http.Json` assembly identity.
