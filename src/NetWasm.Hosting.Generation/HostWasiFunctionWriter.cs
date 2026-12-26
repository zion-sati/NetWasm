// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;

namespace NetWasm.Hosting.Generation;

/// <summary>
/// Serves the WASI functions whose calls complete at once: the environment, output, terminals, clocks, random numbers, exit,
/// and reading the files beside the program.
/// </summary>
public sealed class HostWasiFunctionWriter : IHostWasiFunctionWriter
{
    private const string RootModule = "$root";

    private static readonly HostWasiState Files = new("files",
        new("createProgramFiles(canonical, wasi.files)", [new("host-wasi-files.mjs", "createProgramFiles")]));

    private static readonly HostWasiState Input = new("stdin",
        new("createEmptyInput(canonical)", [new("host-wasi-input.mjs", "createEmptyInput")]));

    private static readonly HostWasiFunction NoTerminal = Call("getNoTerminal(canonical)", "host-wasi-terminal.mjs", "getNoTerminal");

    private static readonly FrozenDictionary<string, HostWasiFunction> Functions = new Dictionary<string, HostWasiFunction>(StringComparer.Ordinal)
    {
        [$"{RootModule}#[thread-yield]"] = new(new("() => 0"), null),
        ["wasi:cli/environment#get-arguments"] = Call("getArguments(canonical, wasi.arguments)", "host-wasi-environment.mjs", "getArguments"),
        ["wasi:cli/environment#get-environment"] = Call("getEnvironment(canonical, wasi.environment)", "host-wasi-environment.mjs", "getEnvironment"),
        ["wasi:cli/environment#get-initial-cwd"] = Call("getNoDirectory(canonical)", "host-wasi-environment.mjs", "getNoDirectory"),
        ["wasi:cli/exit#exit"] = Call("exitWithCode(host.halt)", "host-wasi-exit.mjs", "exitWithCode"),
        ["wasi:cli/exit#exit-with-code"] = Call("exitWithCode(host.halt)", "host-wasi-exit.mjs", "exitWithCode"),
        ["wasi:clocks/monotonic-clock#now"] = Call("monotonicNow", "host-wasi-clock.mjs", "monotonicNow"),
        ["wasi:clocks/system-clock#now"] = Call("systemNow(canonical, wasi.now)", "host-wasi-clock.mjs", "systemNow"),
        ["wasi:random/random#get-random-bytes"] = Call("getRandomBytes(canonical, wasi.random)", "host-wasi-random.mjs", "getRandomBytes"),
        ["wasi:random/random#get-random-u64"] = Call("getRandomU64(wasi.random)", "host-wasi-random.mjs", "getRandomU64"),
        ["wasi:cli/stdin#read-via-stream"] = new(new("stdin.open"), Input),
        ["wasi:cli/stdin#[async-lower][stream-read-0]read-via-stream"] = new(new("stdin.read"), Input),
        ["wasi:cli/stdin#[stream-drop-readable-0]read-via-stream"] = new(new("stdin.drop"), Input),
        ["wasi:cli/stdin#[async-lower][future-read-1]read-via-stream"] = new(new("stdin.readResult"), Input),
        ["wasi:cli/stdin#[future-drop-readable-1]read-via-stream"] = new(new("stdin.drop"), Input),
        ["wasi:filesystem/preopens#get-directories"] = new(new("files.getDirectories"), Files),
        ["wasi:filesystem/types#[async-lower][method]descriptor.open-at"] = new(new("files.openAt"), Files),
        ["wasi:filesystem/types#[method]descriptor.read-via-stream"] = new(new("files.read"), Files),
        ["wasi:filesystem/types#[async-lower][stream-read-0][method]descriptor.read-via-stream"] = new(new("files.readStream"), Files),
        ["wasi:filesystem/types#[stream-drop-readable-0][method]descriptor.read-via-stream"] = new(new("files.dropStream"), Files),
        ["wasi:filesystem/types#[async-lower][future-read-1][method]descriptor.read-via-stream"] = new(new("files.readResult"), Files),
        ["wasi:filesystem/types#[future-drop-readable-1][method]descriptor.read-via-stream"] = new(new("files.dropResult"), Files),
        ["wasi:cli/terminal-stdin#get-terminal-stdin"] = NoTerminal,
        ["wasi:cli/terminal-stdout#get-terminal-stdout"] = NoTerminal,
        ["wasi:cli/terminal-stderr#get-terminal-stderr"] = NoTerminal,
        // The program never has a terminal to drop.
        ["wasi:cli/terminal-input#terminal-input_drop"] = new(new("() => {}"), null),
        ["wasi:cli/terminal-output#terminal-output_drop"] = new(new("() => {}"), null),
    }.Concat(Output("stdout")).Concat(Output("stderr")).ToFrozenDictionary(StringComparer.Ordinal);

    public HostWasiFunction? Write(JavaScriptHostRequest request, WasmFunctionImport import)
    {
        ArgumentNullException.ThrowIfNull(import);
        return (import.Module == RootModule ? RootModule : import.WasiInterface) is { } name
            ? Functions.GetValueOrDefault($"{name}#{import.Name}")
            : null;
    }

    private static HostWasiFunction Call(string code, string module, string helper) => new(new(code, [new(module, helper)]), null);

    private static IEnumerable<KeyValuePair<string, HostWasiFunction>> Output(string stream)
    {
        var state = new HostWasiState(stream,
            new($"createProgramOutput(canonical, wasi.{stream})", [new("host-wasi-output.mjs", "createProgramOutput")]));
        KeyValuePair<string, HostWasiFunction> Function(string prefix, string member) =>
            new($"wasi:cli/{stream}#{prefix}write-via-stream", new(new($"{stream}.{member}"), state));
        return
        [
            Function("[stream-new-0]", "open"),
            Function("", "start"),
            Function("[async-lower][stream-write-0]", "write"),
            Function("[stream-drop-writable-0]", "drop"),
            Function("[async-lower][future-read-1]", "readResult"),
            Function("[future-drop-readable-1]", "drop"),
        ];
    }
}
