// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.IntrinsicTypeRoots;

// The structures' fields reach embedded formatted classes and the structures of ByValArray arrays, which have descriptors
// of their own and which PtrToStructure creates: the classes, and each element's boxed value as it fills the element's
// array. A delegate field converts through its type's marshaller, created where the program converts one.
internal sealed class StructMarshallingRootContributor(
    IStructMarshallingTypeFinder structures,
    IStructureMarshallingClosure structureClosure,
    IArrayTypeRootAdder arrays,
    INativeDelegateMarshallerResolver marshallers) : IIntrinsicRootContributor
{
    private readonly IStructMarshallingTypeFinder _structures = structures ?? throw new ArgumentNullException(nameof(structures));
    private readonly IStructureMarshallingClosure _structureClosure = structureClosure ?? throw new ArgumentNullException(nameof(structureClosure));
    private readonly IArrayTypeRootAdder _arrays = arrays ?? throw new ArgumentNullException(nameof(arrays));
    private readonly INativeDelegateMarshallerResolver _marshallers = marshallers ?? throw new ArgumentNullException(nameof(marshallers));

    public void Contribute(IntrinsicRootSources sources, RuntimeIntrinsicTypeRoots roots)
    {
        ArgumentNullException.ThrowIfNull(sources);
        ArgumentNullException.ThrowIfNull(roots);
        if (!sources.Demands.MarshalStructures) return;
        var types = _structures.Find(sources);
        var reach = _structureClosure.Reach(types);
        roots.StructMarshallingTypes.UnionWith(types);
        roots.StructMarshallingTypes.UnionWith(reach.Types);
        roots.UninitializedObjectTypes.UnionWith(reach.EmbeddedClasses);
        roots.UninitializedObjectTypes.UnionWith(reach.ArrayElements);
        if (sources.Demands.AllocateUninitialized)
        {
            roots.UninitializedObjectTypes.UnionWith(reach.Delegates.Select(_marshallers.Resolve).OfType<CliTypeIdentity>());
        }
        foreach (var element in reach.ArrayElements)
        {
            _arrays.Add(element, sources.Demands, roots);
            roots.AllocatedTypes.Add(element);
        }
        foreach (var element in reach.EnumArrayElements)
        {
            _arrays.Add(element, sources.Demands, roots);
        }
    }
}
