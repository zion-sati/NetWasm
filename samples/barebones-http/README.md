# Barebones HTTP sample

An HTTP handler as a WASI 0.3 component without a core library, garbage
collector or runtime. It answers each request with a line of text.

- `Handler.cs` is the whole program: the two functions that make up the handler,
  and the imports of `wasi:http` and the component model that it calls.
- `BarebonesHttp.csproj` builds it as a `Component` in the `service` world.

[Barebones C#](../../docs/barebones.md#wasi-03-in-a-component) explains the
form. For a service with routes, bodies and `await`, start from
[HTTP services](../../docs/http-services.md) instead.

## Build and serve

The repository's own `global.json` pins the SDK its build uses, so copy this
folder out of the repository first and give it a `global.json` naming the
NetWasm SDK, 0.19.0 or later:

```json
{ "msbuild-sdks": { "NetWasm.Sdk": "0.19.0" } }
```

```bash
dotnet publish -c Release -o publish
wasmtime serve -Sp3 -Scli publish/BarebonesHttp.wasm
curl http://127.0.0.1:8080/
```
