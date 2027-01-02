// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.IntrinsicTypeRoots;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Analysis;

internal static class RuntimeIntrinsicTypeRootPlannerFactory
{
    public static IRuntimeIntrinsicTypeRootPlanner Create(
        IRuntimeIntrinsicRegistry intrinsics,
        INullableTypeResolver nullableTypes,
        ITypeDefinitionResolver typeDefinitions,
        IArrayCreationRootPlanner arrayCreation,
        IStructureMarshallingClosure structureClosure,
        INativeDelegateMarshallerResolver delegateMarshallers,
        ISharedArrayShapeResolver sharedArrays)
    {
        var arrays = new ArrayTypeRootAdder();
        var enums = new EnumDefinitionReader(typeDefinitions);
        return new RuntimeIntrinsicTypeRootPlanner(
            intrinsics,
            new IntrinsicDemandReader(),
            [
                new CreatedArrayRootContributor(arrayCreation),
                new SharedArrayRootContributor(sharedArrays),
                new BoxedElementRootContributor(nullableTypes),
                new NullableUnderlyingRootContributor(nullableTypes),
                new EnumNameRootContributor(arrays),
                new EnumTypeRootContributor(enums, arrays),
                new EnumUnderlyingRootContributor(enums),
                new GenericEnumValueRootContributor(enums, arrays),
                new ClassInitializerRootContributor(),
                new UninitializedObjectRootContributor(nullableTypes, typeDefinitions),
                new StructMarshallingRootContributor(
                    new StructMarshallingTypeFinder(typeDefinitions), structureClosure, arrays, delegateMarshallers),
            ]);
    }
}
