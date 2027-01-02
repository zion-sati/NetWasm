// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.HotReload;

// A running program gains no import, so a first Console.WriteLine or DateTime.UtcNow would start it again. The page's and
// Node's hosts supply all of these. Files, sockets and input stay out: few edits are the first to use them, and they would
// have every page load their providers.
internal sealed class EditHostImportFinder : IEditHostImportFinder
{
    private static readonly FrozenSet<string> Interfaces = FrozenSet.ToFrozenSet(
        ["wasi:clocks/monotonic-clock", "wasi:clocks/system-clock", "wasi:random/random"], StringComparer.Ordinal);
    private static readonly FrozenSet<string> OutputStreams = FrozenSet.ToFrozenSet(["wasi:cli/stdout", "wasi:cli/stderr"], StringComparer.Ordinal);
    // What the program waits for the host with.
    private static readonly FrozenSet<WitFunctionIdentity> Waits = new[]
    {
        "[waitable-set-new]", "[waitable-join]", "[waitable-set-wait]", "[subtask-drop]", "[subtask-cancel]", "[thread-yield]",
    }.Select(static name => new WitFunctionIdentity("$root", name)).ToFrozenSet();

    public ImmutableArray<EntityKey> Find(MetadataCompilationSnapshot metadata, ComponentBoundaryContract world, bool hostTakesOutput)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(world);
        var supplied = world.Imports.Where(import => import.HasManagedBinding && IsSupplied(Unversioned(import.Identity.InterfaceName), hostTakesOutput))
            .Select(static import => import.Identity).ToHashSet();
        if (supplied.Count == 0 && !hostTakesOutput) return [];
        var interfaces = supplied.Select(static import => import.InterfaceName).ToHashSet(StringComparer.Ordinal);
        return [.. metadata.Methods.Where(method => CoreLibrary.Declares(method.Key) && (method.WitImport is { } import
            ? import.IsCanonicalBuiltIn ? interfaces.Contains(import.InterfaceName) || Waits.Contains(import.Identity) : supplied.Contains(import.Identity)
            : hostTakesOutput && WritesOutput(method))).Select(static method => method.Key)];
    }

    private static bool IsSupplied(string interfaceName, bool hostTakesOutput) =>
        Interfaces.Contains(interfaceName) || (!hostTakesOutput && OutputStreams.Contains(interfaceName));

    private static bool WritesOutput(MethodDefinitionModel method) =>
        method.JSImport is { ModuleName: RuntimeAbi.HostModule, FunctionName: RuntimeAbi.HostOutputWrite };

    private static string Unversioned(string interfaceName) => interfaceName.Split('@')[0];
}
