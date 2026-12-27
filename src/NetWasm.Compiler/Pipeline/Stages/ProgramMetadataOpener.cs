// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Interop;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.CallReplacements;

namespace NetWasm.Compiler.Pipeline.Stages;

internal sealed class ProgramMetadataOpener(
    IMetadataCompilationLoader metadata,
    INativeImportBinderFactory nativeBinders,
    INativeVariadicCallPlannerFactory nativeVariadics,
    ICallReplacementApplier callReplacements) : IProgramMetadataOpener
{
    private readonly IMetadataCompilationLoader _metadata = metadata ?? throw new ArgumentNullException(nameof(metadata));
    private readonly INativeImportBinderFactory _nativeBinders =
        nativeBinders ?? throw new ArgumentNullException(nameof(nativeBinders));
    private readonly INativeVariadicCallPlannerFactory _nativeVariadics =
        nativeVariadics ?? throw new ArgumentNullException(nameof(nativeVariadics));
    private readonly ICallReplacementApplier _callReplacements =
        callReplacements ?? throw new ArgumentNullException(nameof(callReplacements));

    public IMetadataCompilationLease Open(CompilerOptions options, IDefinitionAssigner? definitions)
    {
        ArgumentNullException.ThrowIfNull(options);
        return _callReplacements.Apply(_metadata.Load(
            options.EntryAssemblyImagePath ?? options.EntryAssemblyPath,
            options.ReferencePaths,
            options.ReferenceAssemblyAliases is { Count: > 0 } ? options.ReferenceAssemblyAliases : null,
            options.MetadataReferencePaths.IsDefault ? [] : options.MetadataReferencePaths,
            options.OriginalContractReferencePaths.IsDefault ? [] : options.OriginalContractReferencePaths,
            // A barebones program links no library, and its checker reports each import that needs one.
            _nativeBinders.Create(options.Barebones ? null : options.LinkedNativeLibraries),
            _nativeVariadics.Create(options),
            // The program's JavaScript imports bind to the host where a JavaScript host runs the program, as
            // PlatformWorldCapabilities.JavaScriptHost decides; otherwise calling one throws.
            options.UseJavaScriptExportBoundary || options.WitPath is null
                ? JavaScriptImportBinding.HostInterop
                : JavaScriptImportBinding.NoHost,
            definitions), options.CallReplacements);
    }
}
