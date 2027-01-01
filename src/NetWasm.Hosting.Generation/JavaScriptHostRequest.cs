// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Hosting.Generation;

internal static class WasiInterfaceName
{
    public const string SupportedVersion = "0.3";

    /// <summary>A name without its version, or null when it has a version other than 0.3 or one of its updates.</summary>
    public static string? WithoutVersion(string name)
    {
        var version = name.IndexOf('@', StringComparison.Ordinal);
        if (version < 0) return name;
        return (name[(version + 1)..] + ".").StartsWith(SupportedVersion + ".", StringComparison.Ordinal) ? name[..version] : null;
    }
}

/// <summary>A function the final module imports.</summary>
public sealed record WasmFunctionImport(string Module, string Name)
{
    /// <summary>
    /// The name of the WASI interface, without its version, or null for a module that is no interface of WASI 0.3. A
    /// module's name is the interface's with its version, after a prefix with the pointer size where the canonical ABI
    /// defines the call.
    /// </summary>
    public string? WasiInterface
    {
        get
        {
            var name = Module[(Module.IndexOf('|', StringComparison.Ordinal) + 1)..];
            return name.Contains('@', StringComparison.Ordinal) ? WasiInterfaceName.WithoutVersion(name) : null;
        }
    }

    public bool IsFileSystem => WasiInterface?.StartsWith("wasi:filesystem/", StringComparison.Ordinal) == true;
}

/// <summary>
/// A WASI interface the app serves itself, by the name the project gives it, and the URL of the JavaScript module that
/// serves it, or null for a module the app's page or loader gives when it starts the program.
/// </summary>
public sealed record ServedWasiInterface(string Name, string? ModuleUrl)
{
    /// <summary>The interface's name without its version, or null for a version that is not WASI 0.3's.</summary>
    public string? Interface => WasiInterfaceName.WithoutVersion(Name);
}

/// <summary>The clocks, the random source and the network the project lets the program use.</summary>
public sealed record HostGrants(bool WallClock, bool MonotonicClock, bool Randomness, bool Network)
{
    public static HostGrants All { get; } = new(true, true, true, true);
}

/// <summary>The Main that a program's host runs, and whether it returns to the host while it waits.</summary>
public sealed record HostCommand(bool IsAsynchronous);

/// <summary>
/// What a JavaScript host is written from: the program's interop, what its final module imports, and the id both the
/// module and the host carry, so that a host refuses the module of another build.
/// </summary>
public sealed record JavaScriptHostRequest(
    HostInteropManifest Interop,
    ImmutableArray<WasmFunctionImport> Imports,
    string InterfaceId)
{
    // What the program calls to open and read its own files, such as its type names.
    private static readonly FrozenSet<string> OwnFileFunctions = FrozenSet.ToFrozenSet(
    [
        "get-directories",
        "[async-lower][method]descriptor.open-at",
        "[method]descriptor.read-via-stream",
        "[async-lower][stream-read-0][method]descriptor.read-via-stream",
        "[stream-drop-readable-0][method]descriptor.read-via-stream",
        "[async-lower][future-read-1][method]descriptor.read-via-stream",
        "[future-drop-readable-1][method]descriptor.read-via-stream",
    ], StringComparer.Ordinal);

    private const string ServedInput = "wasi:cli/stdin";

    public HostGrants Grants { get; init; } = HostGrants.All;

    /// <summary>Whether the program may use WebAssembly's relaxed SIMD instructions, which not every browser has.</summary>
    public bool RelaxedSimd { get; init; }

    /// <summary>The program's Main, or null for a program whose exports JavaScript calls.</summary>
    public HostCommand? Command { get; init; }

    /// <summary>
    /// Whether the program's collector never collects, as Bump. The host of any other program asks for a collection when it is idle
    /// or quiet.
    /// </summary>
    public bool NeverCollects { get; init; }

    // The calls that return before their work is done: a timer and an HTTP request.
    private static readonly FrozenSet<(string? Interface, string Name)> WaitingFunctions = FrozenSet.ToFrozenSet<(string?, string)>(
    [
        ("wasi:clocks/monotonic-clock", "[async-lower]wait-for"),
        ("wasi:http/client", "[async-lower]send"),
    ]);

    /// <summary>
    /// Whether the program may wait: it calls something that is done later, or its Main is asynchronous, which waits for
    /// JavaScript's promises too. The app may answer any use of its files later.
    /// </summary>
    public bool Waits => Command is { IsAsynchronous: true } || Imports.Any(import =>
        WaitingFunctions.Contains((import.WasiInterface, import.Name))
        || (import.WasiInterface == ServedInput && FindServed(ServedInput) is not null)
        || (import.IsFileSystem && FindServed(FileSystemWasiFunctions.Preopens) is not null));

    /// <summary>Whether the program opens files, if only its own.</summary>
    public bool OpensFiles => Imports.Any(import => import.IsFileSystem);

    /// <summary>Whether the program may read its own symbols files, which it opens or takes from its host.</summary>
    public bool ReadsSymbols => OpensFiles || Imports.Any(import => import is { Module: HostModuleName.Host, Name: "symbols_read" });

    /// <summary>Whether the program does more with files than read its own.</summary>
    public bool UsesFileSystem => Imports.Any(import => import.IsFileSystem && !OwnFileFunctions.Contains(import.Name));

    /// <summary>Whether JavaScript can mount files for the program, which it can only in the host's own file system.</summary>
    public bool MountsFiles => UsesFileSystem && FindServed(FileSystemWasiFunctions.Preopens) is null;

    /// <summary>
    /// The functions of the app's modules that the program calls as they are, for a [WasmImportLinkage] import or a native
    /// archive. The other functions it imports of those modules are [JSImport]s.
    /// </summary>
    public IEnumerable<WasmFunctionImport> UnchangedImports
    {
        get
        {
            var converted = Interop.Imports.Select(import => new WasmFunctionImport(import.Module, import.Name)).ToHashSet();
            var modules = Interop.ImportModules.ToHashSet(StringComparer.Ordinal);
            return Imports.Where(import => modules.Contains(import.Module) && !converted.Contains(import));
        }
    }

    /// <summary>
    /// The imports that neither the program's interop, the runtime's host functions nor the app's modules answer: those of
    /// WASI's and other WIT interfaces, and the Component Model's own.
    /// </summary>
    public IEnumerable<WasmFunctionImport> CanonicalImports
    {
        get
        {
            var answered = Interop.Imports.Select(import => new WasmFunctionImport(import.Module, import.Name))
                .Concat(UnchangedImports).ToHashSet();
            return Imports.Where(import => import.Module != HostModuleName.Host && !answered.Contains(import));
        }
    }

    /// <summary>Whether the canonical imports come from the program's raw adapter, which has every one of them.</summary>
    public bool UsesAdapter { get; init; }

    /// <summary>The WASI interfaces the app serves with functions of its own.</summary>
    public ImmutableArray<ServedWasiInterface> ServedInterfaces { get; init; } = [];

    /// <summary>How the app serves an interface, by its name without a version, or null when it does not.</summary>
    public ServedWasiInterface? FindServed(string name) => ServedInterfaces.FirstOrDefault(served => served.Interface == name);
}
