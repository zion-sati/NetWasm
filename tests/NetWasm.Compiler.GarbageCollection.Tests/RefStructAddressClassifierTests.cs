// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection.Tests;

public sealed class RefStructAddressClassifierTests
{
    private static readonly AssemblyIdentity Assembly = new("RefStructs");
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);

    [Theory]
    [InlineData("address of a ref struct", true)]
    [InlineData("address of a struct", false)]
    [InlineData("address of an object's reference", false)]
    [InlineData("address of a number", false)]
    [InlineData("address of a struct not closed", false)]
    [InlineData("the ref struct itself", false)]
    [InlineData("a pointer to it", false)]
    public void OnlyTheAddressOfARefStructIsOne(string shape, bool isAddress)
    {
        var type = shape switch
        {
            "address of a ref struct" => CliTypeIdentity.ManagedByReference(Named("Reader", isValueType: true)),
            "address of a struct" => CliTypeIdentity.ManagedByReference(Named("Pair", isValueType: true)),
            "address of an object's reference" => CliTypeIdentity.ManagedByReference(Named("Reader", isValueType: false)),
            "address of a number" => CliTypeIdentity.ManagedByReference(Int32),
            "address of a struct not closed" => CliTypeIdentity.ManagedByReference(
                CliTypeIdentity.GenericInstantiation(Named("Reader", isValueType: true), [CliTypeIdentity.GenericParameter(method: false, 0)])),
            "the ref struct itself" => Named("Reader", isValueType: true),
            _ => CliTypeIdentity.UnmanagedPointer(Named("Reader", isValueType: true)),
        };

        Assert.Equal(isAddress, new RefStructAddressClassifier(new Types()).Classify(type));
    }

    [Fact]
    public void ArgumentsAreRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new RefStructAddressClassifier(null!));
        Assert.Throws<ArgumentNullException>(() => new RefStructAddressClassifier(new Types()).Classify(null!));
    }

    private static CliTypeIdentity Named(string name, bool isValueType) => CliTypeIdentity.Named(Assembly, "Tests", name, isValueType);

    private sealed class Types : ITypeDefinitionResolver
    {
        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity) =>
            new(new(Assembly, 0x02000001), "Tests", "Type", true, [], []) { IsByRefLike = identity.CanonicalName.Contains("Reader", StringComparison.Ordinal) };
    }
}
