// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.Tests;

public sealed class MetadataMethodRepositoryTests
{
    [Fact]
    public void GetMethodReturnsKnownMethodAndRejectsMissingKey()
    {
        var repository = new MetadataMethodRepository(
            MetadataActorTestData.One(
                MetadataActorTestData.MethodKey,
                MetadataActorTestData.Method),
            MetadataActorTestData.CreateAvailabilityValidator());

        Assert.Same(
            MetadataActorTestData.Method,
            ((IMethodRepository)repository).GetMethod(MetadataActorTestData.MethodKey));
        var exception = Assert.Throws<CompilerException>(() =>
            ((IMethodRepository)repository).GetMethod(new(new("Missing"), 3)));
        Assert.Equal(DiagnosticCode.UnsupportedMetadata, exception.Diagnostic.Code);
    }

    // A twin key names no metadata row: the repository makes the twin from its method's definition, and rejects a twin
    // key whose method is missing or has no twin.
    [Fact]
    public void GetMethodMakesALoopTwinFromItsMethod()
    {
        var method = MetadataActorTestData.Method with { Key = new(new("Twins"), 0x06000005) };
        var runtimeAsync = method with { Key = new(new("Twins"), 0x06000006), IsRuntimeAsync = true };
        var repository = new MetadataMethodRepository(
            new Dictionary<EntityKey, MethodDefinitionModel> { [method.Key] = method, [runtimeAsync.Key] = runtimeAsync }
                .ToFrozenDictionary(),
            MetadataActorTestData.CreateAvailabilityValidator());

        Assert.Equal(LoopTwins.Definition(method), repository.GetMethod(new(new("Twins"), 0x16000005)));
        Assert.Throws<CompilerException>(() => repository.GetMethod(new(new("Twins"), 0x16000006)));
        Assert.Throws<CompilerException>(() => repository.GetMethod(new(new("Twins"), 0x16000007)));
    }
}
