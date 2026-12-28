// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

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
        { "runtime async", Ordinary with { IsRuntimeAsync = true } },
    };

    [Theory]
    [MemberData(nameof(Others))]
    public void OneWhoseCodeIsNotItsBodyIsNot(string reason, MethodDefinitionModel method)
    {
        Assert.NotNull(reason);
        Assert.False(IsAppendable(method));
    }

    [Theory]
    [MemberData(nameof(EditedMethodFixtures.HostEntries), MemberType = typeof(EditedMethodFixtures))]
    public void OneThatAHostCallsIsNot(string entry) => Assert.False(IsAppendable(EditedMethodFixtures.Enter(Ordinary, entry)));

    [Fact]
    public void OneOfAGenericTypeIsNot() => Assert.False(IsAppendable(Ordinary, typeArity: 1));

    [Fact]
    public void AnInstantiationIs() => Assert.True(IsAppendable(Ordinary with { GenericArity = 1 }, typeArity: 1, constructed: EditedMethodFixtures.Instantiation(0x06000001)));

    [Fact]
    public void AnIntrinsicIsNot() => Assert.False(IsAppendable(Ordinary, intrinsic: true));

    [Fact]
    public void NeedsTheMethodAndTheMetadata()
    {
        Assert.Throws<ArgumentNullException>("method", () => new AppendableMethodClassifier().IsAppendable(null!, null, EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("metadata", () => new AppendableMethodClassifier().IsAppendable(Ordinary, null, null!));
    }

    private static bool IsAppendable(MethodDefinitionModel method, int typeArity = 0, bool intrinsic = false, MethodInstanceModel? constructed = null) =>
        new AppendableMethodClassifier().IsAppendable(method, constructed, EditedMethodFixtures.Metadata(new Types(typeArity), intrinsics: new Intrinsics(intrinsic)));

    private sealed class Types(int arity) : ITypeRepository
    {
        public TypeDefinitionModel GetTypeDefinition(EntityKey key) => ValidationTestData.Type() with { GenericArity = arity };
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
