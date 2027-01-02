// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;

namespace NetWasm.Hosting.Generation;

/// <summary>
/// The functions of a program that uses files, by interface and import. They work on the <c>files</c> of the program, which
/// are the host's own or the app's: what C# reads and writes through streams differs between the two, and so does what changes
/// the files, which brings the host's own operations only for the host's own files.
/// </summary>
public static class FileSystemWasiFunctions
{
    /// <summary>The interface every file comes from, so the app that serves it serves them all.</summary>
    public const string Preopens = "wasi:filesystem/preopens";

    /// <summary>The variable the functions work on.</summary>
    public const string Files = "files";

    private const string Paths = "host-wasi-file-paths.mjs";
    private const string ReadMethod = "[method]descriptor.read-via-stream";
    private const string WriteMethod = "[method]descriptor.write-via-stream";
    private const string ListMethod = "[method]descriptor.read-directory";

    /// <summary>The functions on the files the host has.</summary>
    public static FrozenDictionary<string, HostExpression> BuiltIn { get; } = Create("host-wasi-file-streams.mjs", "host-wasi-file-changes.mjs");

    /// <summary>The functions on the files the app has.</summary>
    public static FrozenDictionary<string, HostExpression> Served { get; } = Create("host-served-file-streams.mjs", Paths);

    private static FrozenDictionary<string, HostExpression> Create(string streamsModule, string changesModule) =>
        new Dictionary<string, HostExpression>(StringComparer.Ordinal)
        {
            [Preopens + "#get-directories"] = Call(Paths, "getDirectories"),
            [Type("descriptor_drop")] = Call(Paths, "dropDescriptor"),
            [Method("create-directory-at")] = Call(changesModule, "createDirectoryAt"),
            [Method("open-at")] = Call(Paths, "openAt"),
            [Method("readlink-at")] = Call(changesModule, "readlinkAt"),
            [Method("remove-directory-at")] = Call(changesModule, "removeDirectoryAt"),
            [Method("rename-at")] = Call(changesModule, "renameAt"),
            [Method("set-size")] = Call(changesModule, "setSize"),
            [Method("set-times-at")] = Call(changesModule, "setTimesAt"),
            [Method("stat")] = Call(Paths, "stat"),
            [Method("stat-at")] = Call(Paths, "statAt"),
            [Method("symlink-at")] = Call(changesModule, "symlinkAt"),
            [Method("sync")] = Call(Paths, "sync"),
            [Method("unlink-file-at")] = Call(changesModule, "unlinkFileAt"),
            [Type(ReadMethod)] = Call(streamsModule, "readFile"),
            [Type("[async-lower][stream-read-0]" + ReadMethod)] = Call(streamsModule, "readFileStream"),
            [Type("[stream-cancel-read-0]" + ReadMethod)] = Call(streamsModule, "cancelReadStream"),
            [Type("[stream-drop-readable-0]" + ReadMethod)] = Call(streamsModule, "dropReadStream"),
            [Type("[async-lower][future-read-1]" + ReadMethod)] = Call(streamsModule, "readOutcome"),
            [Type("[future-cancel-read-1]" + ReadMethod)] = Call(streamsModule, "cancelOutcome"),
            [Type("[future-drop-readable-1]" + ReadMethod)] = Call(streamsModule, "dropOutcome"),
            [Type(ListMethod)] = Call(streamsModule, "readDirectory"),
            [Type("[async-lower][stream-read-0]" + ListMethod)] = Call(streamsModule, "readDirectoryStream"),
            [Type("[stream-drop-readable-0]" + ListMethod)] = Call(streamsModule, "dropReadStream"),
            [Type("[async-lower][future-read-1]" + ListMethod)] = Call(streamsModule, "readOutcome"),
            [Type("[future-drop-readable-1]" + ListMethod)] = Call(streamsModule, "dropOutcome"),
            [Type("[stream-new-0]" + WriteMethod)] = Call(streamsModule, "createWriteStream"),
            [Type(WriteMethod)] = Call(streamsModule, "writeFile"),
            [Type("[async-lower][stream-write-0]" + WriteMethod)] = Call(streamsModule, "writeFileStream"),
            [Type("[stream-drop-writable-0]" + WriteMethod)] = Call(streamsModule, "endWriteStream"),
            [Type("[async-lower][future-read-1]" + WriteMethod)] = Call(streamsModule, "readOutcome"),
            [Type("[future-cancel-read-1]" + WriteMethod)] = Call(streamsModule, "cancelOutcome"),
            [Type("[future-drop-readable-1]" + WriteMethod)] = Call(streamsModule, "dropOutcome"),
        }.ToFrozenDictionary(StringComparer.Ordinal);

    private static string Type(string name) => "wasi:filesystem/types#" + name;

    private static string Method(string name) => Type("[async-lower][method]descriptor." + name);

    private static HostExpression Call(string module, string helper) => new($"{helper}({Files})", [new(module, helper)]);
}
