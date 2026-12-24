// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.HotReload;

// A hot-reload build is prepared like any other, but leaves the program's types open to the ones a patch adds, and
// lets an edit add what it needs; and no caller relies on what the bodies of the patchable methods do now.
internal sealed class HotReloadPreparationBuilder(
    ICompilationPreparationBuilder inner,
    IHotReloadRequestValidator requests) : ICompilationPreparationBuilder
{
    private readonly ICompilationPreparationBuilder _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    private readonly IHotReloadRequestValidator _requests = requests ?? throw new ArgumentNullException(nameof(requests));

    public CompilationPreparation Prepare(MetadataCompilationSnapshot metadata, CompilerOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (options.HotReloadAssemblies.IsEmpty) return _inner.Prepare(metadata, options);
        _requests.Validate(metadata, options);
        return _inner.Prepare(metadata, options with
        {
            OptimizationOverrides = (options.OptimizationOverrides ?? new()) with
            {
                ProgramTypes = ProgramTypesPolicy.Open,
                // Verification compares a served compile's module with a full compile's, which what a patch adds would fail.
                PatchAppends = options.VerifyCompiledUnits ? PatchAppendPolicy.Nothing : PatchAppendPolicy.Missing,
                PatchableAssemblies = new([.. options.HotReloadAssemblies]),
            },
        });
    }
}
