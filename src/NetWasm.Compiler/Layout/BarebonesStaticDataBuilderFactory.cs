// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.StaticData;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Layout;

// Lays out only what a barebones program's code reads: its static fields and string literals. Type descriptors, type and
// exception objects and root tables are the runtime's.
internal sealed class BarebonesStaticDataBuilderFactory(IManagedStaticDataBuilderFactory builders) :
    IManagedStaticDataBuilderFactory
{
    private readonly IManagedStaticDataBuilderFactory _builders = builders ?? throw new ArgumentNullException(nameof(builders));

    public IManagedStaticDataBuilder Create(
        MetadataCompilationSnapshot metadata,
        ITypeRepository typeRepository,
        IFieldRepository fields,
        ITypeFinder typeFinder,
        ITypeDefinitionResolver typeDefinitions,
        ITypeIdentityResolver identities,
        IMetadataIdentityBaseTypeResolver identityBaseTypes,
        ReachableProgram program,
        ManagedTypeLayouts types)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(types);
        if (!program.Barebones)
        {
            return _builders.Create(metadata, typeRepository, fields, typeFinder, typeDefinitions, identities, identityBaseTypes,
                program, types);
        }
        var state = new ManagedStaticDataBuildState { Space = new(BarebonesMemory.StackSize) };
        var allocator = new StaticDataAllocator(state.Space);
        return new BarebonesStaticDataBuilder(
            types.Target,
            state,
            new StaticFieldStorageBuilder(typeRepository, fields, program, types, state, allocator),
            new StringDataBuilder(typeFinder, program, types, types.Target, state, allocator, new StringObjectEncoder()),
            new PreinitializedStaticDataBuilder(fields, program, types, state));
    }
}
