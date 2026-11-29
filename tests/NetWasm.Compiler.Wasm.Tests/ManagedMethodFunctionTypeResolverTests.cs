// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;

namespace NetWasm.Compiler.Wasm.Tests;

using static EmitterTestSupport;

public sealed class ManagedMethodFunctionTypeResolverTests
{
    [Fact]
    public void ResolvesDefinitionAndConstructedInstanceTypesThroughItsContract()
    {
        var program = new FakeProgram();
        var definition = program.GetMethod(EntryKey);
        var instance = new MethodInstanceModel(
            program.GetMethod(ConstructorKey),
            CliTypeIdentity.Named(Assembly, "Test", "Type", isValueType: false),
            [],
            program.GetMethod(ConstructorKey).Signature);

        var definitionType = ResolveDefinition(
            new ManagedMethodFunctionTypeResolver(),
            definition);
        var instanceType = ResolveInstance(
            new ManagedMethodFunctionTypeResolver(),
            instance);

        Assert.True(definitionType.Parameters.SequenceEqual([CliValueKind.I4]));
        Assert.Equal(CliValueKind.I4, definitionType.Result);
        Assert.True(instanceType.Parameters.SequenceEqual([CliValueKind.ManagedReference]));
        Assert.Equal(CliValueKind.Void, instanceType.Result);
    }

    [Fact]
    public void UsesManagedAddressReturnParameterForDefinitionValueTypes()
    {
        var program = new FakeProgram();
        var valueType = CliTypeIdentity.Named(
            Assembly,
            "Test",
            "Result",
            isValueType: true);
        var method = program.GetMethod(EntryKey) with
        {
            Signature = new MethodSignatureModel(
                valueType,
                [CliTypeIdentity.FromStackKind(CliValueKind.ValueType)]),
        };

        var result = ResolveDefinition(
            new ManagedMethodFunctionTypeResolver(),
            method);

        Assert.True(result.Parameters.SequenceEqual(
            [CliValueKind.ManagedAddress, CliValueKind.ManagedAddress]));
        Assert.Equal(CliValueKind.Void, result.Result);
    }

    // A value type parameter that still holds a generic parameter has no layout to pass by its fields: it goes by
    // address even where the classifier would split a closed one.
    [Fact]
    public void AnOpenValueTypeParameterPassesByAddress()
    {
        var program = new FakeProgram();
        var pair = CliTypeIdentity.GenericInstantiation(CliTypeIdentity.Named(Assembly, "Test", "Pair`1", isValueType: true),
            [CliTypeIdentity.GenericParameter(method: true, 0)]);
        var method = program.GetMethod(EntryKey) with
        {
            Signature = new MethodSignatureModel(CliTypeIdentity.FromStackKind(CliValueKind.Void), [pair]),
        };

        var result = ResolveDefinition(new ManagedMethodFunctionTypeResolver(new SplitsEverything()), method);

        Assert.True(result.Parameters.SequenceEqual([CliValueKind.ManagedAddress]));
        // A closed one splits where there is a classifier, and goes by address where there is none.
        var closed = method with
        {
            Signature = new MethodSignatureModel(CliTypeIdentity.FromStackKind(CliValueKind.Void),
                [CliTypeIdentity.GenericInstantiation(CliTypeIdentity.Named(Assembly, "Test", "Pair`1", isValueType: true),
                    [CliTypeIdentity.FromStackKind(CliValueKind.I4)])]),
        };
        Assert.True(ResolveDefinition(new ManagedMethodFunctionTypeResolver(new SplitsEverything()), closed).Parameters
            .SequenceEqual([CliValueKind.I4]));
        Assert.True(ResolveDefinition(new ManagedMethodFunctionTypeResolver(), closed).Parameters
            .SequenceEqual([CliValueKind.ManagedAddress]));
    }

    private sealed class SplitsEverything : NetWasm.Compiler.Wasm.Emission.StructResults.IStructResultClassifier
    {
        public NetWasm.Compiler.Wasm.Emission.StructResults.StructResultShape? Classify(CliTypeIdentity type) =>
            new(type, [new(0, 4, CliTypeIdentity.FromStackKind(CliValueKind.I4), CliValueKind.I4)], 4);
    }

    [Fact]
    public void ResolvesStaticAndValueTypeInstanceReceivers()
    {
        var program = new FakeProgram();
        var resolver = new ManagedMethodFunctionTypeResolver();
        var staticInstance = new MethodInstanceModel(
            program.GetMethod(EntryKey),
            CliTypeIdentity.Named(Assembly, "Test", "StaticType", isValueType: false),
            [],
            program.GetMethod(EntryKey).Signature);
        var valueTypeInstance = new MethodInstanceModel(
            program.GetMethod(ConstructorKey),
            CliTypeIdentity.Named(Assembly, "Test", "ValueType", isValueType: true),
            [],
            program.GetMethod(ConstructorKey).Signature);

        var staticResult = resolver.Resolve(staticInstance);
        var valueTypeResult = resolver.Resolve(valueTypeInstance);

        Assert.True(staticResult.Parameters.SequenceEqual([CliValueKind.I4]));
        Assert.True(valueTypeResult.Parameters.SequenceEqual(
            [CliValueKind.ManagedAddress]));
    }

    [Fact]
    public void UsesManagedAddressReturnParameterForConstructedValueTypes()
    {
        var program = new FakeProgram();
        var valueType = CliTypeIdentity.Named(
            Assembly,
            "Test",
            "Result",
            isValueType: true);
        var instance = new MethodInstanceModel(
            program.GetMethod(ConstructorKey),
            CliTypeIdentity.Named(Assembly, "Test", "Owner", isValueType: false),
            [],
            new MethodSignatureModel(valueType, []));

        var result = ResolveInstance(
            new ManagedMethodFunctionTypeResolver(),
            instance);

        Assert.True(result.Parameters.SequenceEqual(
            [CliValueKind.ManagedAddress, CliValueKind.ManagedReference]));
        Assert.Equal(CliValueKind.Void, result.Result);
    }

    private delegate WasmFunctionType DefinitionResolver(
        IManagedMethodFunctionTypeResolver resolver,
        MethodDefinitionModel method);

    private delegate WasmFunctionType InstanceResolver(
        IManagedMethodFunctionTypeResolver resolver,
        MethodInstanceModel method);

    private static readonly DefinitionResolver ResolveDefinition =
        static (resolver, method) => resolver.Resolve(method);

    private static readonly InstanceResolver ResolveInstance =
        static (resolver, method) => resolver.Resolve(method);
}
