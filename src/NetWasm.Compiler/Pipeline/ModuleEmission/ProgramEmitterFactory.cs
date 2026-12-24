// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Emission;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Wasm;
using NetWasm.Compiler.Wasm.Emission;

namespace NetWasm.Compiler.Pipeline.ModuleEmission;

internal sealed class ProgramEmitterFactory(
    IManagedWasmEmitterFactory emitters,
    IValueLayoutResolverFactory valueResolvers,
    IValueLayoutProviderFactory valueProviders,
    ITypeLayoutProviderFactory typeProviders,
    IInstanceFieldLayoutProviderFactory instanceFields,
    IStaticFieldLayoutProviderFactory staticFields,
    IStaticDataLayoutProviderFactory staticData,
    IMemberDescriptorLayoutProviderFactory memberDescriptors,
    IManagedExceptionObjectProviderFactory exceptionObjects) : IProgramEmitterFactory
{
    private readonly IManagedWasmEmitterFactory _emitters = emitters ?? throw new ArgumentNullException(nameof(emitters));
    private readonly IValueLayoutResolverFactory _valueResolvers =
        valueResolvers ?? throw new ArgumentNullException(nameof(valueResolvers));
    private readonly IValueLayoutProviderFactory _valueProviders =
        valueProviders ?? throw new ArgumentNullException(nameof(valueProviders));
    private readonly ITypeLayoutProviderFactory _typeProviders =
        typeProviders ?? throw new ArgumentNullException(nameof(typeProviders));
    private readonly IInstanceFieldLayoutProviderFactory _instanceFields =
        instanceFields ?? throw new ArgumentNullException(nameof(instanceFields));
    private readonly IStaticFieldLayoutProviderFactory _staticFields =
        staticFields ?? throw new ArgumentNullException(nameof(staticFields));
    private readonly IStaticDataLayoutProviderFactory _staticData =
        staticData ?? throw new ArgumentNullException(nameof(staticData));
    private readonly IMemberDescriptorLayoutProviderFactory _memberDescriptors =
        memberDescriptors ?? throw new ArgumentNullException(nameof(memberDescriptors));
    private readonly IManagedExceptionObjectProviderFactory _exceptionObjects =
        exceptionObjects ?? throw new ArgumentNullException(nameof(exceptionObjects));

    public IManagedModuleEmitter Create(ProgramMetadataServices metadata, ManagedLayoutSnapshot layouts)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(layouts);
        var values = _valueResolvers.Create(metadata.TypeDefinitions, metadata.Fields, layouts.Target,
            layouts.TypeLayouts.ValueLayoutState);
        return _emitters.Create(
            metadata.Types,
            metadata.TypeDefinitions,
            metadata.Fields,
            metadata.Methods,
            metadata.Symbols,
            metadata.TypeClassifier,
            metadata.Intrinsics,
            layouts,
            _valueProviders.Create(values),
            _typeProviders.Create(metadata.TypeDefinitions, layouts),
            _instanceFields.Create(layouts),
            _staticFields.Create(layouts),
            _staticData.Create(layouts),
            _memberDescriptors.Create(layouts),
            layouts,
            _exceptionObjects.Create(layouts),
            layouts);
    }
}
