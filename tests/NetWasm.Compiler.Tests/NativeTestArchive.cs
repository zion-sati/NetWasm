// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Diagnostics;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// Static archives of C and C++ sources, built by the pinned Emscripten's clang without a C library.
internal static class NativeTestArchive
{
    private static readonly string[] s_muslIncludes = ["arch/emscripten", "arch/generic", "src/internal", "src/include", "include"];

    public static string Build(string directory, string name, string source, WasmTarget target, params string[] options)
    {
        var tools = Path.Combine(Root(), "upstream", "bin");
        var file = Path.Combine(directory, name);
        var width = target == WasmTarget.Wasm64 ? "wasm64" : "wasm32";
        File.WriteAllText(file, source);
        Run(Path.Combine(tools, "clang"),
            [$"--target={width}-unknown-unknown", "-O1", "-ffreestanding", .. options, "-c", file, "-o", $"{file}.{width}.o"]);
        Run(Path.Combine(tools, "llvm-ar"), ["rcs", $"{file}.{width}.a", $"{file}.{width}.o"]);
        return $"{file}.{width}.a";
    }

    // The math archive of the runtime pack: the same sources, of the pinned Emscripten's musl.
    public static string BuildMath(TestAssets assets, WasmTarget target)
    {
        var tools = Path.Combine(Root(), "upstream", "bin");
        var musl = Path.Combine(Root(), "upstream", "emscripten", "system", "lib", "libc", "musl");
        var width = target == WasmTarget.Wasm64 ? "wasm64" : "wasm32";
        var directory = Directory.CreateDirectory(Path.Combine(assets.Directory, $"math-{width}")).FullName;
        var sources = File.ReadLines(Path.Combine(assets.Root, "src", "NetWasm.Runtime", "speed-libm-sources.txt"))
            .Where(static line => line.Length != 0 && line[0] != '#').Select(source => Path.Combine(musl, "src", "math", source))
            .Append(Path.Combine(musl, "src", "fenv", "fenv.c")).ToArray();
        Run(Path.Combine(tools, "clang"),
            [$"--target={width}-unknown-emscripten", "-c", "-O2", "-std=c99", "-D_XOPEN_SOURCE=700", "-fno-builtin", "-w", "-ffunction-sections",
                .. s_muslIncludes.Select(path => $"-I{Path.Combine(musl, path)}"),
                .. sources], directory);
        var archive = Path.Combine(directory, "math.a");
        Run(Path.Combine(tools, "llvm-ar"),
            ["rcs", archive, .. sources.Select(source => Path.Combine(directory, Path.ChangeExtension(Path.GetFileName(source), ".o")))]);
        return archive;
    }

    private static string Root()
    {
        var root = Environment.GetEnvironmentVariable("NETWASM_EMSDK_ROOT");
        Assert.False(string.IsNullOrWhiteSpace(root), "NETWASM_EMSDK_ROOT names the pinned Emscripten SDK.");
        return root!;
    }

    private static void Run(string tool, IEnumerable<string> arguments, string directory = "")
    {
        using var process = Process.Start(new ProcessStartInfo(tool, arguments) { RedirectStandardError = true, WorkingDirectory = directory })!;
        var error = process.StandardError.ReadToEnd();
        ProcessExits.Wait(process, tool);
        Assert.True(process.ExitCode == 0, error);
    }
}
