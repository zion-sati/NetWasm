# System.Net.Http.Json

Pass source-generated metadata: a `JsonTypeInfo<T>`, a `JsonSerializerContext`,
or `JsonSerializerOptions` with a `TypeInfoResolver`. Options without one need
reflection-based serialization, which NetWasm does not provide, so the call
throws `InvalidOperationException`.

`System.Net.Http.Json` is part of NetWasm.App, the framework every
`net10.0-netwasm` project (and the deprecated `netwasm0.1`) references, so a
project uses it with no package reference. NetWasm does not change it: the
NetWasm.App.Ref and NetWasm.App.Runtime packs carry .NET's own assembly.
