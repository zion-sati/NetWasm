# Changelog

Every NetWasm release, newest first. Each version links to its release notes.

| Version | Highlights |
| --- | --- |
| [0.19.0](releases/0.19.0.md) | Barebones C# (experimental), delegates and structs across native calls, regular expressions compiled when you build, a smaller JavaScript host |
| [0.18.1](releases/0.18.1.md) | A fix for `wasi:http` services, whose responses 0.18.0 cut after 4 to 25 KB |
| [0.18.0](releases/0.18.0.md) | Loop compile fixes, faster `double.ToString` and iterators |
| [0.17.1](releases/0.17.1.md) | Security release: .NET 11.0.1's servicing fixes (CVE-2026-136570, CVE-2026-128145) and the .NET SDK 11.0.101 |
| [0.17.0](releases/0.17.0.md) | Code splitting, sorts and calls specialized for known arguments, time zones as desktop .NET on Linux, JavaScript interop without a JavaScript host, almost 4 GiB of `wasm32` memory |
| [0.16.1](releases/0.16.1.md) | Large applications compile faster, library packages carry their JavaScript modules, .NET 11's `System.Text.Json` and primitive types, smaller programs |
| [0.16.0](releases/0.16.0.md) | Runtime async in WebAssembly, debugging by C# line, calls that dispatch to what reaches them |
| [0.15.2](releases/0.15.2.md) | HTTP service handlers that finish under the JavaScript host |
| [0.15.1](releases/0.15.1.md) | Loops in exception handlers, `Math` as .NET computes it, a JavaScript host that releases what calls held |
| [0.15.0](releases/0.15.0.md) | NuGet packages under `net10.0-netwasm`, native ones included; the generational NetWasmGen collector; collection while a program waits; TLS clients |
| [0.14.2](releases/0.14.2.md) | Bump builds of programs that use `ArrayPool` |
| [0.14.1](releases/0.14.1.md) | `O3` builds of methods inlining makes too large |
| [0.14.0](releases/0.14.0.md) | .NET Standard libraries, the framework in the box |
| [0.13.0](releases/0.13.0.md) | Programs carry no type names, calls through unmanaged function pointers, smaller programs |
| [0.12.2](releases/0.12.2.md) | Sockets under Node.js, and calls that cost the same however much is alive |
| [0.12.1](releases/0.12.1.md) | Exit codes |
| [0.12.0](releases/0.12.0.md) | WASI 0.3, with files, sockets and HTTP services |
| [0.11.3](releases/0.11.3.md) | Native libraries can use Wasm SIMD |
| [0.11.2](releases/0.11.2.md) | Faster delegate calls and span loops, and a compiler that needs half the memory |
| [0.11.1](releases/0.11.1.md) | Faster loops, arrays, frames and delegate calls |
| [0.11.0](releases/0.11.0.md) | Rebuilds that compile only what changed |
| [0.10.8](releases/0.10.8.md) | CoreLib results that match .NET 11 |
| [0.10.7](releases/0.10.7.md) | SIMD, a loop vectorizer and faster generated code |
| [0.10.6](releases/0.10.6.md) | Variant interfaces through implicit implementations |
| [0.10.5](releases/0.10.5.md) | nwc, a native compiler |
| [0.10.4](releases/0.10.4.md) | WIT values without a copy |
| [0.10.3](releases/0.10.3.md) | Faster interop and smaller apps |
| [0.10.2](releases/0.10.2.md) | Faster array and loop code |
| [0.10.1](releases/0.10.1.md) | Faster code and an asynchronous `Main` |
| [0.10.0](releases/0.10.0.md) | GC revamp |
| [0.9.0](releases/0.9.0.md) | C# modules for web pages |
| [0.8.1](https://github.com/zion-sati/NetWasm/releases/tag/v0.8.1) | Interpreted `Regex` matches and UTF-8 decimal parsing fixed |
| [0.8.0](releases/0.8.0.md) | C# just beat Rust at Wasm size |
| [0.7.1](https://github.com/zion-sati/NetWasm/releases/tag/v0.7.1) | Browser project compilation and linking |
| [0.7.0](https://github.com/zion-sati/NetWasm/releases/tag/v0.7.0) | Compact becomes the default garbage collector |
| [0.6.0](https://github.com/zion-sati/NetWasm/releases/tag/v0.6.0) | C# Web Workers, Wasm interop and library improvements |
| [0.5.0](https://github.com/zion-sati/NetWasm/releases/tag/v0.5.0) | The roadmap to 1.0, and release candidates built once for preview and stable |
| [0.4.3](https://github.com/zion-sati/NetWasm/releases/tag/v0.4.3) | The program that prints 42 shrinks from 91,294 to 84,513 bytes |
| [0.4.2](https://github.com/zion-sati/NetWasm/releases/tag/v0.4.2) | Compiler correctness: static initialization, exception cleanup, conversions and math |
| [0.4.1](https://github.com/zion-sati/NetWasm/releases/tag/v0.4.1) | Type compatibility and array semantics across variance, array ranks and nullable boxing |
| [0.4.0](https://github.com/zion-sati/NetWasm/releases/tag/v0.4.0) | C# 15 qualification |
| [0.3.0](https://github.com/zion-sati/NetWasm/releases/tag/v0.3.0) | Native build tools restore through NuGet |
