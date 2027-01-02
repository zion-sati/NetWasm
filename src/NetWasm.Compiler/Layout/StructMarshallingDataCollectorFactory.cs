// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.NativeStructs;

namespace NetWasm.Compiler.Layout;

// Composes the collector over the planner of the structures' native layouts.
internal static class StructMarshallingDataCollectorFactory
{
    public static StructMarshallingDataCollector Create(
        ITypeDefinitionResolver typeDefinitions,
        IFieldRepository fields,
        ImmutableArray<MethodDefinitionModel> methods,
        IMetadataIdentityBaseTypeResolver baseTypes,
        INativeStructSource structs,
        INativeDelegateMarshallerResolver delegateMarshallers,
        ReachableProgram program,
        ManagedTypeLayouts types,
        ManagedStaticDataBuildState state) =>
        new(typeDefinitions, fields, methods, NativeStructurePlannerFactory.Create(structs, baseTypes), delegateMarshallers, program, types, state);
}
