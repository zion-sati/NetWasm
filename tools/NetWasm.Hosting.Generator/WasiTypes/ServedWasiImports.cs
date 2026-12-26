// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Text.RegularExpressions;
using NetWasm.Hosting.Generation;

namespace NetWasm.Hosting.Generator.WasiTypes;

/// <summary>
/// The functions of WASI between the generated host and an app that serves an interface, by interface. A program also
/// imports calls on the streams and handles these give, which are the host's own.
/// </summary>
internal static partial class ServedWasiImports
{
    // The host gives the app what C# wrote to a file when C# ends the write.
    private const string WriteFile = "[method]descriptor.write-via-stream";

    // What http-messages.mjs has. C# sends requests without options.
    private static readonly string[] HttpClasses =
    [
        "[constructor]fields", "[static]fields.from-list", "[method]fields.get", "[method]fields.has", "[method]fields.set",
        "[method]fields.delete", "[method]fields.get-and-delete", "[method]fields.append", "[method]fields.copy-all",
        "[method]fields.clone",
        "[static]request.new", "[static]request.consume-body", "[method]request.get-method", "[method]request.set-method",
        "[method]request.get-path-with-query", "[method]request.set-path-with-query", "[method]request.get-scheme",
        "[method]request.set-scheme", "[method]request.get-authority", "[method]request.set-authority",
        "[method]request.get-options", "[method]request.get-headers",
        "[method]request-options.get-connect-timeout", "[method]request-options.get-first-byte-timeout",
        "[method]request-options.get-between-bytes-timeout",
        "[static]response.new", "[static]response.consume-body", "[method]response.get-status-code",
        "[method]response.set-status-code", "[method]response.get-headers",
    ];

    public static FrozenDictionary<string, ImmutableArray<ServedWasiImport>> All { get; } = ServedWasiFunctions.All
        .SelectMany(served => served.Value.Keys.Select(import => (Interface: served.Key, Import: import)))
        .Concat(FileSystemWasiFunctions.Served.Keys.Select(key => key.Split('#')).Select(key => (Interface: key[0], Import: key[1])))
        .Select(import => (import.Interface, Name: AppFunction().Match(import.Import).Groups["name"].Value))
        .Where(import => import.Name.Length > 0)
        .Select(import => (import.Interface, Import: new ServedWasiImport(import.Name) { GetsWholeStreams = import.Name == WriteFile }))
        .Append((Interface: ServedHttpWasiFunctionWriter.Client, Import: new("send") { ClassesOf = ServedHttpWasiFunctionWriter.Types }))
        .Concat(HttpClasses.Select(name => (Interface: ServedHttpWasiFunctionWriter.Types, Import: new ServedWasiImport(name) { IsGiven = true })))
        .GroupBy(served => served.Interface, served => served.Import)
        .ToFrozenDictionary(imports => imports.Key, imports => imports.ToImmutableArray(), StringComparer.Ordinal);

    [GeneratedRegex(@"^(\[async-lower\])?(?<name>(\[method\])?[a-z0-9.-]+)$", RegexOptions.ExplicitCapture)]
    private static partial Regex AppFunction();
}
