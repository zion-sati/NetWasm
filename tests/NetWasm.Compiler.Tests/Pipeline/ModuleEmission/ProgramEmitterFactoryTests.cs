// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Emission;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Pipeline.ModuleEmission;
using NetWasm.Compiler.Wasm;
using NetWasm.Compiler.Wasm.Emission;

namespace NetWasm.Compiler.Tests.Pipeline.ModuleEmission;

public sealed class ProgramEmitterFactoryTests
{
    [Fact]
    public void TheEmitterReadsTheProgramThroughItsLayouts()
    {
        var services = EmissionFixtures.Services();
        var layouts = EmissionFixtures.Layouts();
        var resolver = EmissionFixtures.Fake<IValueLayoutResolver>(None);
        var values = EmissionFixtures.Fake<IValueLayoutProvider>(None);
        var types = EmissionFixtures.Fake<ITypeLayoutProvider>(None);
        var instanceFields = EmissionFixtures.Fake<IInstanceFieldLayoutProvider>(None);
        var staticFields = EmissionFixtures.Fake<IStaticFieldLayoutProvider>(None);
        var staticData = EmissionFixtures.Fake<IStaticDataLayout>(None);
        var members = EmissionFixtures.Fake<IMemberDescriptorLayout>(None);
        var exceptions = EmissionFixtures.Fake<IManagedExceptionObjectProvider>(None);
        var emitter = EmissionFixtures.Fake<IManagedModuleEmitter>(None);
        object?[]? given = null;
        var factory = new ProgramEmitterFactory(
            EmissionFixtures.Fake<IManagedWasmEmitterFactory>((_, arguments) =>
            {
                given = arguments;
                return emitter;
            }),
            Making<IValueLayoutResolverFactory>(resolver, services.TypeDefinitions, services.Fields, layouts.Target,
                layouts.TypeLayouts.ValueLayoutState),
            Making<IValueLayoutProviderFactory>(values, resolver),
            Making<ITypeLayoutProviderFactory>(types, services.TypeDefinitions, layouts),
            Making<IInstanceFieldLayoutProviderFactory>(instanceFields, layouts),
            Making<IStaticFieldLayoutProviderFactory>(staticFields, layouts),
            Making<IStaticDataLayoutProviderFactory>(staticData, layouts),
            Making<IMemberDescriptorLayoutProviderFactory>(members, layouts),
            Making<IManagedExceptionObjectProviderFactory>(exceptions, layouts));

        Assert.Same(emitter, factory.Create(services, layouts));

        object?[] expected =
        [
            services.Types, services.TypeDefinitions, services.Fields, services.Methods, services.Symbols, services.TypeClassifier,
            services.Intrinsics, layouts, values, types, instanceFields, staticFields, staticData, members, layouts, exceptions, layouts,
        ];
        Assert.Equal(expected.Length, given!.Length);
        for (var index = 0; index < expected.Length; index++) Assert.Same(expected[index], given[index]);
    }

    private static object? None(MethodInfo method, object?[] arguments) => null;

    private static T Making<T>(object made, params object[] expected) where T : class => EmissionFixtures.Fake<T>((_, arguments) =>
    {
        Assert.Equal(expected.Length, arguments.Length);
        for (var index = 0; index < expected.Length; index++) Assert.Same(expected[index], arguments[index]);
        return made;
    });
}
