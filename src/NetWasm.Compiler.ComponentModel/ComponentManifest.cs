// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ComponentModel;

public sealed record ComponentManifest(
    int Version,
    string Package,
    string World,
    string Target,
    string WasiVersion,
    string CanonicalStringEncoding,
    string NormalizedWitSha256,
    string WasmToolsVersion,
    ImmutableArray<string> ImportedInterfaces,
    ImmutableArray<string> ExportedInterfaces,
    ImmutableArray<string> ImportedFunctions,
    ImmutableArray<string> ExportedFunctions)
{
    public ComponentJavaScriptBoundary JavaScript { get; init; } =
        ComponentJavaScriptBoundary.Empty;

    public ComponentAdapterVersions Adapters { get; init; } =
        ComponentAdapterVersions.None;
}

public sealed record ComponentJavaScriptBoundary(
    ImmutableArray<ComponentJavaScriptImport> Imports,
    ImmutableArray<ComponentJavaScriptExport> Exports)
{
    public static ComponentJavaScriptBoundary Empty { get; } = new([], []);
}

public sealed record ComponentJavaScriptImport(
    string Module,
    string Name,
    ImmutableArray<string> Parameters,
    string Result,
    string? AsyncReturn);

public sealed record ComponentJavaScriptExport(
    string Name,
    ImmutableArray<string> Parameters,
    string Result,
    string? AsyncReturn);

public sealed record ComponentAdapterVersions(
    string? Jco,
    string? Preview3Shim)
{
    public static ComponentAdapterVersions None { get; } = new(null, null);
}

public sealed record ComponentManifestInputs(
    ComponentJavaScriptBoundary JavaScript,
    ComponentAdapterVersions Adapters)
{
    public ImmutableArray<HostInteropWitImport> WitImports { get; init; } = [];

    // The modules a raw import may name: [WasmImportLinkage] libraries and the declared import and JavaScript modules.
    // A component may declare them, but what it links may not import from one.
    public ImmutableArray<string> ImportModules { get; init; } = [];
}
