// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.StaticData;
using NetWasm.Compiler.Layout.MemberDescriptors;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Layout;

internal static class MemberDescriptorDataBuilderFactory
{
    public static IMemberDescriptorDataBuilder Create(
        ITypeFinder typeFinder,
        ITypeDefinitionResolver typeDefinitions,
        IFieldRepository fieldRepository,
        ReachableProgram program,
        ManagedTypeLayouts types,
        WasmTargetLayout target,
        ManagedStaticDataBuildState state,
        IStaticDataAllocator allocator)
    {
        var offsets = new DescriptorFieldOffsetResolver(fieldRepository, types);
        var typeIds = new DescriptorTypeIdResolver(types);
        var fields = new DescriptorFieldWriter(offsets, target);
        var owners = new DescriptorOwnerWriter(offsets, typeIds, typeDefinitions, state);
        var names = new DescriptorNameWriter(fields, program, state);
        return new MemberDescriptorDataBuilder(
            typeFinder,
            program,
            state,
            new DescriptorReserver(types, target, allocator),
            new AccessorPropertyIndexer(),
            new ParameterTypeTableWriter(typeIds, allocator),
            new MethodDescriptorWriter(owners, new MethodDescriptorFlagReader(program), fields, names, typeIds, state),
            new FieldDescriptorWriter(owners, fields, names, typeIds),
            new PropertyDescriptorWriter(fields, names, typeIds, state));
    }
}
