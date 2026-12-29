// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.StaticData;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Wasm.Emission;

namespace NetWasm.Compiler.Pipeline.HotReload;

// A hot-reload build is prepared like any other, but leaves the program's types open to the ones a patch adds, and
// lets an edit add what it needs; and no caller relies on what the bodies of the patchable methods do now. Nor does a
// load of a field that no code writes read its default: the running program may have written it, with code an edit took away.
// No constructor relies on every caller giving it a new object, since an edit may be the first that does not, and a constructor
// of a library could then not be replaced.
internal sealed class HotReloadPreparationBuilder(
    ICompilationPreparationBuilder inner,
    IHotReloadRequestValidator requests,
    IEditHostImportFinder hostImports,
    ITypeNameReceiverFinder typeNames,
    IAddedFieldStorageFinder addedFields) : ICompilationPreparationBuilder
{
    // The table of a running program's types is written again where it is with those an edit adds.
    private static readonly ImmutableDictionary<StaticDataKind, int> TypeTableRoom =
        ImmutableDictionary<StaticDataKind, int>.Empty.Add(StaticDataKind.TypeTable, 128 * 1024);

    private readonly ICompilationPreparationBuilder _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    private readonly IHotReloadRequestValidator _requests = requests ?? throw new ArgumentNullException(nameof(requests));
    private readonly IEditHostImportFinder _hostImports = hostImports ?? throw new ArgumentNullException(nameof(hostImports));
    private readonly ITypeNameReceiverFinder _typeNames = typeNames ?? throw new ArgumentNullException(nameof(typeNames));
    private readonly IAddedFieldStorageFinder _addedFields = addedFields ?? throw new ArgumentNullException(nameof(addedFields));

    public CompilationPreparation Prepare(MetadataCompilationSnapshot metadata, CompilerOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (options.HotReloadAssemblies.IsEmpty) return _inner.Prepare(metadata, options);
        _requests.Validate(metadata, options);
        var prepared = _inner.Prepare(metadata, options with
        {
            OptimizationOverrides = (options.OptimizationOverrides ?? new()) with
            {
                ProgramTypes = ProgramTypesPolicy.Open,
                // Verification compares a served compile's module with a full compile's, which what a patch adds would fail.
                PatchAppends = options.VerifyCompiledUnits ? PatchAppendPolicy.Nothing : PatchAppendPolicy.Missing,
                PatchableAssemblies = new([.. options.HotReloadAssemblies]),
                UnwrittenStaticFieldFolding = ManagedUnwrittenStaticFieldFolding.Disabled,
            },
        });
        var receiver = options.EmitTypeNames ? _typeNames.Find(metadata) : (EntityKey?)null;
        return prepared with
        {
            ReachabilityRoots = prepared.ReachabilityRoots with
            {
                Methods =
                [
                    .. prepared.ReachabilityRoots.Methods,
                    .. _hostImports.Find(metadata, prepared.ComponentContract, options.UseJavaScriptExportBoundary && options.HostTakesOutput),
                    .. _addedFields.Find(metadata),
                ],
                InvokedMethods = receiver is { } method ? [.. prepared.ReachabilityRoots.InvokedMethods, method] : prepared.ReachabilityRoots.InvokedMethods,
            },
            TypeNameReceiver = receiver,
            ProvesYoungConstructors = false,
            Numbers = new()
            {
                SpareTypeIds = PatchReserve.HotReload.TypeIds,
                SpareStaticRoots = PatchReserve.HotReload.StaticRoots,
                Rooms = TypeTableRoom,
            },
        };
    }
}
