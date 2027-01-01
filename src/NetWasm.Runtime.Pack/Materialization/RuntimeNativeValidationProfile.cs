// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Runtime.Pack.Materialization;

internal sealed record RuntimeNativeValidationProfile(
    int Version,
    ImmutableArray<string> Features,
    ImmutableArray<RuntimeNativeImportContract> Imports)
{
    // A plain core module's runtime imports nothing from WASI or the Component Model: its
    // contract keeps only the runtime's own imports, so any WASI import is undeclared. Its random
    // bits come from a function of NetWasm's that the host supplies, in place of WASI's.
    public RuntimeNativeValidationProfile WithoutWasi() => this with
    {
        Imports =
        [
            .. Imports.Where(import => !IsWasiOrComponentModel(import.Module)),
            .. Imports.Where(IsWasiRandom).Select(import => import with { Module = import.Module.Replace(WasiRandom, HostRandom, System.StringComparison.Ordinal) }),
        ],
    };

    private const string WasiRandom = "|wasi:random/random@0.3";
    private const string HostRandom = "|netwasm:runtime/random@1";

    private static bool IsWasiRandom(RuntimeNativeImportContract import) =>
        import.Name == "get-random-u64" && import.Module.EndsWith(WasiRandom, System.StringComparison.Ordinal);

    private static bool IsWasiOrComponentModel(string module) =>
        module == "$root" || module.StartsWith("wasi:", System.StringComparison.Ordinal) ||
        module.Contains("|wasi:", System.StringComparison.Ordinal);
}

internal sealed record RuntimeNativeImportContract(
    string Module,
    string Name,
    ImmutableArray<byte> Parameters,
    ImmutableArray<byte> Results,
    bool Required);
