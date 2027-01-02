// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class AppendableMethodClassifierTests
{
    private static readonly MethodDefinitionModel Ordinary = ValidationTestData.Method();

    [Fact]
    public void AMethodWithItsOwnCodeIs() => Assert.True(IsAppendable(Ordinary));

    public static TheoryData<string, MethodDefinitionModel> Others => new()
    {
        { "no body", Ordinary with { RelativeVirtualAddress = 0 } },
        { "generic", Ordinary with { GenericArity = 1 } },
    };

    [Theory]
    [MemberData(nameof(Others))]
    public void OneWhoseCodeIsNotItsBodyIsNot(string reason, MethodDefinitionModel method)
    {
        Assert.NotNull(reason);
        Assert.False(IsAppendable(method));
    }

    // Its body and the function that goes on with it are methods of their own, without IL.
    [Fact]
    public void ARuntimeAsyncMethodAndWhatGoesWithItAre() => Assert.All(
        [Ordinary with { IsRuntimeAsync = true }, Ordinary with { RelativeVirtualAddress = 0, RuntimeAsyncBodyOf = Ordinary.Key }, Ordinary with { RelativeVirtualAddress = 0, RuntimeAsyncResumer = Ordinary.Key }],
        static method => Assert.True(IsAppendable(method)));

    [Theory]
    [MemberData(nameof(EditedMethodFixtures.HostEntries), MemberType = typeof(EditedMethodFixtures))]
    public void OneThatAHostCallsIsNot(string entry) => Assert.False(IsAppendable(EditedMethodFixtures.Enter(Ordinary, entry)));

    [Fact]
    public void OneOfAGenericTypeIsNot() => Assert.False(IsAppendable(Ordinary, typeArity: 1));

    [Fact]
    public void AnInstantiationIs() => Assert.True(IsAppendable(Ordinary with { GenericArity = 1 }, typeArity: 1, constructed: EditedMethodFixtures.Instantiation(0x06000001)));

    [Theory]
    [InlineData("FindByName", false)]
    [InlineData("GetNestedTypes", false)]
    [InlineData("GetInterfaces", true)]
    public void OneThatSearchesTheProgramsTypesIsNot(string name, bool appendable) =>
        Assert.Equal(appendable, new AppendableMethodClassifier().IsAppendable(Ordinary with { Name = name }, null,
            EditedMethodFixtures.Metadata(new Types(0, "System", "Type"), intrinsics: new Intrinsics(false))));

    [Fact]
    public void AnIntrinsicIsNot() => Assert.False(IsAppendable(Ordinary, intrinsic: true));

    // Its code went with its type.
    [Fact]
    public void OneOfATypeThatIsGoneIsNot()
    {
        var metadata = EditedMethodFixtures.Metadata(new Types(0), intrinsics: new Intrinsics(false), remaining: new HashSet<EntityKey> { Ordinary.DeclaringType });

        Assert.False(new AppendableMethodClassifier().IsAppendable(Ordinary, null, metadata));
        Assert.False(new AppendableMethodClassifier().IsAppendable(Ordinary, EditedMethodFixtures.Instantiation(0x06000001), metadata));
    }

    [Fact]
    public void NeedsTheMethodAndTheMetadata()
    {
        Assert.Throws<ArgumentNullException>("method", () => new AppendableMethodClassifier().IsAppendable(null!, null, EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("metadata", () => new AppendableMethodClassifier().IsAppendable(Ordinary, null, null!));
    }

    private static bool IsAppendable(MethodDefinitionModel method, int typeArity = 0, bool intrinsic = false, MethodInstanceModel? constructed = null) =>
        new AppendableMethodClassifier().IsAppendable(method, constructed, EditedMethodFixtures.Metadata(new Types(typeArity), intrinsics: new Intrinsics(intrinsic)));

    private sealed class Types(int arity, string space = "App", string name = "Owner") : ITypeRepository
    {
        public TypeDefinitionModel GetTypeDefinition(EntityKey key) => ValidationTestData.Type() with { GenericArity = arity, Namespace = space, Name = name };
    }

    private sealed class Intrinsics(bool intrinsic) : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic found)
        {
            found = default!;
            return intrinsic;
        }
    }
}
