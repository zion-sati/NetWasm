# System.Text.Json

`System.Text.Json` is built from .NET 11's sources. It includes the
upstream-compatible mutable JSON DOM: `JsonNode`, `JsonObject`, `JsonArray`, and
`JsonValue`, including synchronous parsing, mutation, parent/ownership tracking,
deep cloning/equality, and `JsonSerializer` node conversion. DOM
serialization/deserialization uses the same generated
`JsonTypeInfo`/`JsonSerializerContext` contract as the rest of the library. The
source generator's metadata covers .NET 11's collection and value types:
interface, concurrent, immutable, stack and queue collections, `Memory<T>`,
`DateOnly`, `TimeOnly`, `Half`, `Int128`, `UInt128`, the IEEE decimals and
`BFloat16`. Reflection-based metadata discovery, dynamic-code fallback and
schema export remain outside the reflection-free support boundary.

NetWasm.App.Ref carries .NET 11's `System.Text.Json` source generator, which
turns `[JsonSerializable]` declarations into reflection-free metadata.

`System.Text.Json` is part of NetWasm.App, the framework every `net10.0-netwasm`
project (and the deprecated `netwasm0.1`) references, so a project uses it with
no package reference. It is built from this directory into the NetWasm.App.Ref
and NetWasm.App.Runtime packs and keeps .NET's `System.Text.Json` assembly
identity.
