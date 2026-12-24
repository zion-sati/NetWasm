// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Analysis.Delegates;

namespace NetWasm.Compiler.Analysis.Reachability.Expansion;

internal sealed class IntrinsicTypeRootApplier(
    IDelegateTypeRecognizer delegateTypes,
    ITypeDefinitionResolver typeDefinitions) : IIntrinsicTypeRootApplier
{
    private readonly IDelegateTypeRecognizer _delegateTypes = delegateTypes ??
        throw new ArgumentNullException(nameof(delegateTypes));
    private readonly ITypeDefinitionResolver _typeDefinitions = typeDefinitions ??
        throw new ArgumentNullException(nameof(typeDefinitions));

    public void Apply(ReachabilitySession session, RuntimeIntrinsicTypeRootPlan intrinsicRoots)
    {
        foreach (var type in intrinsicRoots.RuntimeTypes)
        {
            session.AddRuntimeType(type);
            session.AddConstructedType(type);
        }
        foreach (var type in intrinsicRoots.InitializedTypes)
        {
            session.EnsureTypeInitialized(_typeDefinitions.ResolveTypeIdentity(type).Key, type);
        }
        // GetUninitializedObject allocates these without a constructor; delegates are
        // rejected before allocation.
        foreach (var type in intrinsicRoots.UninitializedObjectTypes.Where(type => !_delegateTypes.Recognize(type)))
        {
            session.AddRuntimeType(type);
            session.AddConstructedType(type);
            session.AddAllocatedType(type);
            session.State.UninitializedObjectTypes.Add(type);
        }
        session.State.StructMarshallingTypes.UnionWith(intrinsicRoots.StructMarshallingTypes);
        // Structure marshalling makes its structures' array fields from their element's Type.
        foreach (var type in intrinsicRoots.StructMarshallingTypes) session.State.TypeSwitches.See(type);
        session.State.StructMarshallingFieldNames |= intrinsicRoots.StructMarshallingFieldNames;
        if (intrinsicRoots.StructMarshallingConstructors)
        {
            foreach (var type in intrinsicRoots.StructMarshallingTypes)
            {
                session.AddStructureConstructor(type);
            }
        }
        foreach (var type in intrinsicRoots.AllocatedTypes)
        {
            session.AddAllocatedType(type);
        }
    }
}
