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
    private readonly IDelegateStubLayer _delegates;

    public AssemblyStructStubLayer(INativeStructStubLayer imports, IFunctionPointerStubLayer functionPointers,
        IDelegateStubLayer delegates)
    {
        _imports = imports ?? throw new ArgumentNullException(nameof(imports));
        _functionPointers = functionPointers ?? throw new ArgumentNullException(nameof(functionPointers));
        _delegates = delegates ?? throw new ArgumentNullException(nameof(delegates));
    }

    public void Lay(AssemblyDefinitions definitions, IAssemblyStructSource structs, bool disablesRuntimeMarshalling)
    {
        ArgumentNullException.ThrowIfNull(definitions);
        ArgumentNullException.ThrowIfNull(structs);
        // A P/Invoke may name a struct declared after it, so stubs are laid out once every type is read.
        var methods = definitions.Methods.Keys.ToArray();
        // A delegate over a native function needs its stub either way; without runtime marshalling it only calls.
        foreach (var token in methods)
        {
            structs.Missed = false;
            _delegates.Lay(definitions, token, structs);
            if (structs.Missed) definitions.CrossAssemblyDelegates.Add(token);
        }
        if (disablesRuntimeMarshalling) return;
        foreach (var token in methods)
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
