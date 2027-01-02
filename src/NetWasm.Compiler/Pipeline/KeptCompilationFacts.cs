// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;
using NetWasm.Compiler.ComponentModel.HotReload;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Pipeline.Warnings;
using NetWasm.Compiler.Wasm;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline;

/// <summary>
/// What a host writes beside a compile's module, kept with the compile so one the early
/// cutoff serves from it has the same: the options it ran with, its static data end,
/// interop manifest, function imports, native imports and callback support, runtime
/// features, entry point, and its symbols sidecars.
/// </summary>
internal sealed record KeptCompilationFacts(
    string Options,
    int StaticDataEnd,
    HostInteropManifest InteropManifest,
    ImmutableArray<WasmFunctionImport> FunctionImports,
    ImmutableArray<string> RuntimeFeatures,
    int? EntryPointToken,
    bool SynchronousEntry,
    [property: JsonIgnore] byte[]? TypeSymbols,
    [property: JsonIgnore] byte[]? MethodSymbols)
{
    // The digest of the runtime type names the build ID was taken over, so a compile served from this one can take
    // the ID again over its own method symbols.
    public byte[]? TypeSymbolsDigest { get; init; }

    // In a hot-reload build, the functions its module calls through its table.
    public ImmutableArray<int> SlottedFunctions { get; init; } = [];

    // What edits since added to a hot-reload build's module; none where they may add nothing.
    public PatchLedger? PatchLedger { get; init; }

    // Which hot-reload build edits made of the last one compiled in full; null for that one itself (IdOf).
    public string? HotReloadId { get; init; }

    // What differs in a hot-reload build's module from the last one made whole; none where it is that one.
    public BaseModuleChanges? BaseChanges { get; init; }

    // The methods edited since the compile that analyzed the kept program, which still holds them as they were.
    public ImmutableArray<EntityKey> EditedSince { get; init; } = [];

    // The methods whose calls name a module to JSHost.ImportAsync, where the program names any.
    public ImmutableArray<string> ModuleNamingMethods { get; init; } = [];

    // What the build is told of the program, again by a compile served from this one.
    public ImmutableArray<ProgramWarning> Warnings { get; init; } = [];

    // What the link needs of the native code the program calls and that calls it.
    public ImmutableArray<WasmNativeImport> NativeImports { get; init; } = [];
    public WasmNativeCallbackSupportArtifact? NativeCallbackSupport { get; init; }

    // Which hot-reload build the compile's module is (HotReloadBuild.Id).
    public string IdOf(byte[] module) => HotReloadId ?? HotReloadBuild.Identify(module);

    // The compile with these facts. The symbols sidecars, a large program's longest facts, stay outside the JSON, which holds
    // no value of theirs past 125 MB.
    public UnitKeptCompile In(UnitKeptCompile compile)
    {
        ArgumentNullException.ThrowIfNull(compile);
        return compile with
        {
            Facts = JsonSerializer.SerializeToUtf8Bytes(this, KeptCompilationFactsJsonContext.Default.KeptCompilationFacts),
            TypeSymbols = TypeSymbols,
            MethodSymbols = MethodSymbols,
        };
    }

    // The facts kept, or none for bytes of another shape.
    public static KeptCompilationFacts? Read(UnitKeptCompile compile)
    {
        ArgumentNullException.ThrowIfNull(compile);
        if (compile.Facts.Length == 0) return null;
        try
        {
            return JsonSerializer.Deserialize(compile.Facts, KeptCompilationFactsJsonContext.Default.KeptCompilationFacts) is { } facts
                ? facts with { TypeSymbols = compile.TypeSymbols, MethodSymbols = compile.MethodSymbols }
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static KeptCompilationFacts Of(string optionsFingerprint, ModuleCompilationResult result) => new(
        optionsFingerprint,
        result.StaticDataEnd,
        result.InteropManifest,
        result.FunctionImports,
        result.RuntimeFeatures,
        result.EntryPointToken,
        result.SynchronousEntry,
        result.TypeSymbols?.Bytes,
        result.MethodSymbols?.Bytes)
    {
        SlottedFunctions = result.SlottedFunctions,
        PatchLedger = result.PatchLedger,
        BaseChanges = result.BaseChanges,
        Warnings = result.Warnings,
        NativeImports = result.NativeImports,
        NativeCallbackSupport = result.NativeCallbackSupport,
    };
}

[JsonSerializable(typeof(KeptCompilationFacts))]
[ExcludeFromCodeCoverage]
internal sealed partial class KeptCompilationFactsJsonContext : JsonSerializerContext;
