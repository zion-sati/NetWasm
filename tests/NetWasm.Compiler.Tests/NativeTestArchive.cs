// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Diagnostics;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// Static archives of C and C++ sources, built by the pinned Emscripten's clang without a C library.
internal static class NativeTestArchive
{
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

    private static string Root()
    {
        var root = Environment.GetEnvironmentVariable("NETWASM_EMSDK_ROOT");
        Assert.False(string.IsNullOrWhiteSpace(root), "NETWASM_EMSDK_ROOT names the pinned Emscripten SDK.");
        return root!;
    }

    private static void Run(string tool, IEnumerable<string> arguments)
    {
        using var process = Process.Start(new ProcessStartInfo(tool, arguments) { RedirectStandardError = true })!;
        var error = process.StandardError.ReadToEnd();
        ProcessExits.Wait(process, tool);
        Assert.True(process.ExitCode == 0, error);
    }
}
