// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Planning.ModulePlans;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;
using static NetWasm.Compiler.Wasm.Tests.ModulePlans.ModulePlanFixtures;

namespace NetWasm.Compiler.Wasm.Tests.ModulePlans;

public sealed class ManagedDefinitionOrdererTests
{
    [Fact]
    public void EachGroupIsInTheIdentitiesOrder()
    {
        var order = Order(["d", "a"], MethodEmission("d", 1), MethodEmission("c", 2), MethodEmission("a", 3), MethodEmission("b", 4));

        Assert.Equal([("b", Key(4)), ("c", Key(2))], order.Methods.Select(static method => (method.Identity.CanonicalName, method.MethodKey)));
        Assert.Equal(["a", "d"], order.ConstructedMethods.Select(static identity => identity.CanonicalName));
    }

    // Two instances of one definition are constructed methods, so only the definitions' keys must differ.
    [Fact]
    public void ConstructedMethodsMayShareTheirDefinition() =>
        Assert.Equal(2, Order(["a", "b"], MethodEmission("a", 1), MethodEmission("b", 1)).ConstructedMethods.Length);

    [Theory]
    [InlineData("a", 2)]
    [InlineData("b", 1)]
    public void ADefinitionIsUniqueByKeyAndByIdentity(string identity, int token)
    {
        var exception = Assert.Throws<CompilerException>(() => Order([], MethodEmission("a", 1), MethodEmission(identity, token)));

        Assert.Equal(DiagnosticCode.CompilerInvariant, exception.Diagnostic.Code);
        Assert.Contains("DUPLICATE_MANAGED_DEFINITION", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void NeedsARequest() => Assert.Throws<ArgumentNullException>(() => new ManagedDefinitionOrderer().Order(null!, []));

    private static ManagedDefinitionOrder Order(string[] constructed, params StructuredMethodEmission[] emissions) =>
        new ManagedDefinitionOrderer().Order(
            Request() with { ConstructedMethods = constructed.ToDictionary(static name => name, static _ => Body(Definition(9), null)) },
            [.. emissions]);
}
