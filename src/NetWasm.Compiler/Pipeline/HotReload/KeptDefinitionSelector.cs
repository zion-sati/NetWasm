// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.Inputs.Definitions;

namespace NetWasm.Compiler.Pipeline.HotReload;

// Only a hot-reload build patches a running program, whose code and data name everything as it was compiled. A list of
// replaced calls names methods by their images' tokens.
internal sealed class KeptDefinitionSelector : IKeptDefinitionSelector
{
    public IDefinitionAssigner? Select(CompilerOptions options, LastCompilationInputs? last)
    {
        ArgumentNullException.ThrowIfNull(options);
        return last is null || options.HotReloadAssemblies.IsEmpty || options.VerifyCompiledUnits || !options.CallReplacements.IsDefaultOrEmpty
            ? null
            : KeptDefinitionAssignerFactory.Create(last.Inputs);
    }
}
