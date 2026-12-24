// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Metadata.Assemblies.StructStubs;

internal sealed class CrossAssemblyStructStubLayer : ICrossAssemblyStructStubLayer
{
    private readonly INativeStructStubLayer _imports;
    private readonly IFunctionPointerStubLayer _functionPointers;

    public CrossAssemblyStructStubLayer(INativeStructStubLayer imports, IFunctionPointerStubLayer functionPointers)
    {
        _imports = imports ?? throw new ArgumentNullException(nameof(imports));
        _functionPointers = functionPointers ?? throw new ArgumentNullException(nameof(functionPointers));
    }

    public void Lay(AssemblyDefinitions definitions, INativeStructSource compilation)
    {
        ArgumentNullException.ThrowIfNull(definitions);
        ArgumentNullException.ThrowIfNull(compilation);
        foreach (var token in definitions.CrossAssemblyStructMethods) _imports.Lay(definitions, token, compilation);
        foreach (var row in definitions.CrossAssemblyCalliSignatures) _functionPointers.Lay(definitions, row, compilation);
    }
}
