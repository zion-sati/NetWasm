// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;

namespace NetWasm.Hosting.Generation;

/// <summary>
/// The standard streams an app serves. The app has one function for each, which gives or takes the stream; the program's
/// other calls for it are the host's own, on what they share.
/// </summary>
public static class ServedWasiStreams
{
    private const string Read = "read-via-stream";
    private const string Write = "write-via-stream";

    public static HostWasiState Input { get; } =
        new("stdin", new("createServedInput(canonical, waits.waitables)", [new("host-served-input.mjs", "createServedInput")]))
        {
            Needs = HostWasiStates.Waits,
        };

    public static HostWasiState Output { get; } = CreateOutput("stdout");

    public static HostWasiState Error { get; } = CreateOutput("stderr");

    /// <summary>The calls on an open stream, by interface and import.</summary>
    public static FrozenDictionary<string, HostWasiFunction> Calls { get; } = new[]
    {
        AskingApp("[async-lower][stream-read-0]" + Read, "read"),
        AskingApp("[stream-drop-readable-0]" + Read, "end"),
        AskingApp("[async-lower][future-read-1]" + Read, "readResult"),
        Call(Input, "[future-drop-readable-1]" + Read, "drop"),
    }.Concat(OutputCalls(Output)).Concat(OutputCalls(Error)).ToFrozenDictionary(StringComparer.Ordinal);

    private static HostWasiState CreateOutput(string name) =>
        new(name, new("createServedOutput(host, canonical)", [new("host-served-output.mjs", "createServedOutput")]));

    // The host reads the app's stream when the program does, so the app's own code runs then.
    private static KeyValuePair<string, HostWasiFunction> AskingApp(string import, string member) => new(
        $"wasi:cli/stdin#{import}",
        new(new($"serveFunction(host, \"wasi:cli/stdin readViaStream\", stdin.{member})", [new("host-served-functions.mjs", "serveFunction")]), Input));

    private static KeyValuePair<string, HostWasiFunction> Call(HostWasiState stream, string import, string member) =>
        new($"wasi:cli/{stream.Variable}#{import}", new(new($"{stream.Variable}.{member}"), stream));

    private static IEnumerable<KeyValuePair<string, HostWasiFunction>> OutputCalls(HostWasiState stream) =>
    [
        Call(stream, "[stream-new-0]" + Write, "open"),
        Call(stream, "[async-lower][stream-write-0]" + Write, "write"),
        Call(stream, "[stream-drop-writable-0]" + Write, "end"),
        Call(stream, "[async-lower][future-read-1]" + Write, "readResult"),
        Call(stream, "[future-drop-readable-1]" + Write, "drop"),
    ];
}
