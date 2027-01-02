// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;

namespace NetWasm.Hosting.Generation;

/// <summary>
/// A WASI function an app can serve: its JavaScript name, and the helper that gives the program what it returns.
/// </summary>
public sealed record ServedWasiFunction(string JavaScriptName, HostHelper Serve)
{
    /// <summary>What the host gives <see cref="Serve"/> before the app's function.</summary>
    public string Given { get; init; } = "canonical";

    /// <summary>What the function shares with others of the program.</summary>
    public HostWasiState? State { get; init; }
}

/// <summary>The WASI interfaces an app can serve, and their functions by the names the program imports.</summary>
public static class ServedWasiFunctions
{
    private const string Environment = "host-served-environment.mjs";
    private const string Values = "host-served-values.mjs";

    public static FrozenDictionary<string, FrozenDictionary<string, ServedWasiFunction>> All { get; } =
        new Dictionary<string, FrozenDictionary<string, ServedWasiFunction>>(StringComparer.Ordinal)
        {
            ["wasi:cli/environment"] = Functions(
                ("get-arguments", "getArguments", Environment, "serveArguments"),
                ("get-environment", "getEnvironment", Environment, "serveEnvironment"),
                ("get-initial-cwd", "getInitialCwd", Environment, "serveDirectory")),
            ["wasi:cli/stderr"] = Stream("write-via-stream", "writeViaStream", new("host-served-output.mjs", "serveOutput"), ServedWasiStreams.Error),
            ["wasi:cli/stdin"] = Stream("read-via-stream", "readViaStream", new("host-served-input.mjs", "serveInput"), ServedWasiStreams.Input),
            ["wasi:cli/stdout"] = Stream("write-via-stream", "writeViaStream", new("host-served-output.mjs", "serveOutput"), ServedWasiStreams.Output),
            ["wasi:clocks/monotonic-clock"] = new Dictionary<string, ServedWasiFunction>(StringComparer.Ordinal)
            {
                ["get-resolution"] = new("getResolution", new(Values, "serveU64")),
                ["now"] = new("now", new(Values, "serveU64")),
                ["[async-lower]wait-for"] = new("waitFor", new("host-served-waits.mjs", "serveWait"))
                {
                    Given = "host, waits.subtasks",
                    State = HostWasiStates.Waits,
                },
            }.ToFrozenDictionary(StringComparer.Ordinal),
            ["wasi:clocks/system-clock"] = Functions(
                ("get-resolution", "getResolution", Values, "serveU64"),
                ("now", "now", Values, "serveInstant")),
            ["wasi:random/insecure"] = Functions(
                ("get-insecure-random-bytes", "getInsecureRandomBytes", Values, "serveBytes"),
                ("get-insecure-random-u64", "getInsecureRandomU64", Values, "serveU64")),
            ["wasi:random/insecure-seed"] = Functions(
                ("get-insecure-seed", "getInsecureSeed", Values, "serveSeed")),
            ["wasi:random/random"] = Functions(
                ("get-random-bytes", "getRandomBytes", Values, "serveBytes"),
                ("get-random-u64", "getRandomU64", Values, "serveU64")),
        }.ToFrozenDictionary(StringComparer.Ordinal);

    private static FrozenDictionary<string, ServedWasiFunction> Stream(string import, string javaScriptName, HostHelper serve, HostWasiState state) =>
        new Dictionary<string, ServedWasiFunction>(StringComparer.Ordinal)
        {
            [import] = new(javaScriptName, serve) { Given = state.Variable, State = state },
        }.ToFrozenDictionary(StringComparer.Ordinal);

    private static FrozenDictionary<string, ServedWasiFunction> Functions(
        params (string Import, string JavaScriptName, string File, string Serve)[] functions) =>
        functions.ToFrozenDictionary(
            function => function.Import,
            function => new ServedWasiFunction(function.JavaScriptName, new(function.File, function.Serve)),
            StringComparer.Ordinal);
}
