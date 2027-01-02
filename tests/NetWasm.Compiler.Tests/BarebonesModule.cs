// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Diagnostics;
using System.Text.Json;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// Compiles a barebones program and calls its exports the way any host does: it instantiates the module with only what the
// program imports.
internal static class BarebonesModule
{
    // Exports Entry.Run(int) as "run".
    public const string Exports = """

        public static class Exports
        {
            [System.Runtime.InteropServices.UnmanagedCallersOnly(EntryPoint = "run")]
            public static int Run(int input) => Entry.Run(input);
        }
        """;

    // For a System library of the test's own: `new` takes memory from static data and never gives any back.
    public const string Allocator = """

        namespace NetWasm
        {
            internal static unsafe class ObjectAllocator
            {
                private struct Words { public long A, B, C, D, E, F, G, H; }
                private struct Memory { public Words A, B, C, D, E, F, G, H; }

                private static Memory s_memory;
                private static int s_used;

                private static void* AllocateObject(nuint size, int typeId)
                {
                    fixed (Memory* memory = &s_memory)
                    {
                        var value = (byte*)memory + s_used;
                        s_used += ((int)size + 7) & -8;
                        *(int*)value = typeId;
                        return value;
                    }
                }

                private static void* AllocateArray(int length, nuint elementSize, int typeId, int elementTypeId) => null;
            }
        }

        """;

    // What `new` and Delete call. It counts what is still allocated, and starts over when that is nothing.
    private const string Counting = """
        extern unsigned char __heap_base;
        static __SIZE_TYPE__ used;
        static int live;
        void *malloc(__SIZE_TYPE__ size) {
          unsigned char *memory = &__heap_base + used;
          __SIZE_TYPE__ end = (__SIZE_TYPE__)memory + size, held = __builtin_wasm_memory_size(0) * 65536;
          if (end < size) return 0;
          if (end > held && __builtin_wasm_memory_grow(0, (end - held + 65535) / 65536) == (__SIZE_TYPE__)-1) return 0;
          used += (size + 15) & ~(__SIZE_TYPE__)15;
          live++;
          return memory;
        }
        void free(void *memory) { if (memory && --live == 0) used = 0; }
        int count(void) { return live; }
        """;

    // Every import throws the string "host" when its first argument is 13, and otherwise returns its arguments' sum plus 5.
    private const string Runner = """
        const fs = require("node:fs");
        const module = new WebAssembly.Module(fs.readFileSync(process.argv[1]));
        const calls = JSON.parse(process.argv[2]);
        const imports = {};
        for (const { module: from, name } of WebAssembly.Module.imports(module)) {
          (imports[from] ??= {})[name] = (...values) => {
            if (values[0] === 13) throw "host";
            return values.reduce((sum, value) => sum + value, 5);
          };
        }
        const shared = process.argv[3] === "together" ? new WebAssembly.Instance(module, imports) : null;
        const results = calls.map(([name, ...values]) => {
          try {
            return `${(shared ?? new WebAssembly.Instance(module, imports)).exports[name](...values)}`;
          } catch (error) {
            return error instanceof WebAssembly.RuntimeError ? "trap" : `${error}`;
          }
        });
        console.log(JSON.stringify({
          results,
          imports: WebAssembly.Module.imports(module).map(value => `${value.kind} ${value.module}.${value.name}`),
          exports: WebAssembly.Module.exports(module).map(value => `${value.kind} ${value.name}`),
        }));
        """;

    public static (string Library, string Path) CountingAllocator(TestAssets assets, WasmTarget target) =>
        ("counting", NativeTestArchive.Build(assets.Directory, "counting.c", Counting, target, "-fno-builtin"));

    public static CompilationResult Compile(string assembly, string[] references, FinalWasmOptimization optimization,
        WasmTarget target = WasmTarget.Wasm32, params (string Library, string Path)[] archives) =>
        NetWasmCompiler.Compile(new CompilerOptions(assembly, [.. references], "", "", [], target,
            EntryPointKind: CompilerEntryPointKind.Library, Optimization: optimization)
        {
            Barebones = true,
            NativeArchives = [.. archives],
        });

    // The export's result, or "trap".
    public static string Run(CompilationResult compiled, string directory, int input) =>
        Call(compiled, directory, ["run", input]).Results[0];

    // Each call is an export's name and its arguments, and gets an instance of its own.
    public static BarebonesRun Call(CompilationResult compiled, string directory, params object[][] calls) =>
        Call(compiled.ApplicationModule, directory, calls);

    // The calls go to one instance, in their order.
    public static BarebonesRun CallTogether(CompilationResult compiled, string directory, params object[][] calls) =>
        Call(compiled.ApplicationModule, directory, "together", calls);

    public static BarebonesRun Call(byte[] module, string directory, params object[][] calls) => Call(module, directory, "apart", calls);

    private static BarebonesRun Call(byte[] module, string directory, string instances, object[][] calls)
    {
        var path = Path.Combine(directory, "barebones.wasm");
        File.WriteAllBytes(path, module);
        return JsonSerializer.Deserialize<BarebonesRun>(Start("node", "-e", Runner, path, JsonSerializer.Serialize(calls), instances), Json)!;
    }

    public static string RunInWasmtime(CompilationResult compiled, string directory, int input)
    {
        var path = Path.Combine(directory, "barebones.wasm");
        File.WriteAllBytes(path, compiled.ApplicationModule);
        return Start("wasmtime", "run", "--invoke", "run", path, input.ToString(System.Globalization.CultureInfo.InvariantCulture)).Trim();
    }

    // What the module's _start prints.
    public static string RunCommandInWasmtime(CompilationResult compiled, string directory)
    {
        var path = Path.Combine(directory, "barebones.wasm");
        File.WriteAllBytes(path, compiled.ApplicationModule);
        return Start("wasmtime", "run", path);
    }

    // What the module prints as a component of the command world.
    public static string RunComponentInWasmtime(CompilationResult compiled, TestAssets assets)
    {
        var path = Path.Combine(assets.Directory, "barebones.wasm");
        var embedded = Path.Combine(assets.Directory, "barebones.embedded.wasm");
        var component = Path.Combine(assets.Directory, "barebones.component.wasm");
        File.WriteAllBytes(path, compiled.ApplicationModule);
        Start("wasm-tools", "component", "embed", "--world", "command", Path.Combine(assets.Root, "src", "NetWasm.Toolchain", "wit"), path, "-o", embedded);
        Start("wasm-tools", "component", "new", embedded, "-o", component);
        return Start("wasmtime", "run", "-Sp3", component);
    }

    // The module as text.
    public static string Text(CompilationResult compiled, string directory)
    {
        var path = Path.Combine(directory, "barebones.wasm");
        File.WriteAllBytes(path, compiled.ApplicationModule);
        return Start("wasm-tools", "print", path);
    }

    // The numbers of the module's sections, in their order.
    public static List<byte> Sections(byte[] module)
    {
        var found = new List<byte>();
        for (var position = 8; position < module.Length;)
        {
            found.Add(module[position++]);
            var (size, shift) = (0, 0);
            byte part;
            do
            {
                part = module[position++];
                size |= (part & 0x7f) << shift;
                shift += 7;
            }
            while ((part & 0x80) != 0);
            position += size;
        }
        return found;
    }

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private static string Start(string program, params string[] arguments)
    {
        var start = new ProcessStartInfo(program) { RedirectStandardError = true, RedirectStandardOutput = true };
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        using var process = Process.Start(start) ?? throw new InvalidOperationException($"failed to start {program}");
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        ProcessExits.Wait(process, $"{program} running a barebones module");
        Assert.True(process.ExitCode == 0, error.GetAwaiter().GetResult());
        return output.GetAwaiter().GetResult();
    }
}

internal sealed record BarebonesRun(string[] Results, string[] Imports, string[] Exports);
