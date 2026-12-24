// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using System.Reflection.Metadata.Ecma335;

namespace NetWasm.Compiler.Metadata.Assemblies.StructStubs;

internal sealed class AssemblyStructStubLayer : IAssemblyStructStubLayer
{
    private readonly INativeStructStubLayer _imports;
    private readonly IFunctionPointerStubLayer _functionPointers;

    public AssemblyStructStubLayer(INativeStructStubLayer imports, IFunctionPointerStubLayer functionPointers)
    {
        _imports = imports ?? throw new ArgumentNullException(nameof(imports));
        _functionPointers = functionPointers ?? throw new ArgumentNullException(nameof(functionPointers));
    }

    public void Lay(AssemblyDefinitions definitions, IAssemblyStructSource structs)
    {
        ArgumentNullException.ThrowIfNull(definitions);
        ArgumentNullException.ThrowIfNull(structs);
        // A P/Invoke may name a struct declared after it, so stubs are laid out once every type is read.
        foreach (var token in definitions.Methods.Keys.ToArray())
        {
            structs.Missed = false;
            _imports.Lay(definitions, token, structs);
            if (structs.Missed) definitions.CrossAssemblyStructMethods.Add(token);
        }
        for (var row = 1; row <= definitions.Reader.GetTableRowCount(TableIndex.StandAloneSig); row++)
        {
            structs.Missed = false;
            _functionPointers.Lay(definitions, row, structs);
            if (structs.Missed) definitions.CrossAssemblyCalliSignatures.Add(row);
        }
    }
}
