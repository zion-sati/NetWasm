// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Diagnostics;
using System.Text.Json;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;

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
        const results = calls.map(([name, ...values]) => {
          try {
            return `${new WebAssembly.Instance(module, imports).exports[name](...values)}`;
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

    public static BarebonesRun Call(byte[] module, string directory, params object[][] calls)
    {
        var path = Path.Combine(directory, "barebones.wasm");
        File.WriteAllBytes(path, module);
        return JsonSerializer.Deserialize<BarebonesRun>(Start("node", "-e", Runner, path, JsonSerializer.Serialize(calls)), Json)!;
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
