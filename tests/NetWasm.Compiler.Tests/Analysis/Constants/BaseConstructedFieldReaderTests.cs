// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static NonNullTestSupport;

public sealed class BaseConstructedFieldReaderTests
{
    private static readonly EntityKey Derived = new(Assembly, 0x02000001);
    private static readonly EntityKey Middle = new(Assembly, 0x02000002);
    private static readonly EntityKey Root = new(Assembly, 0x02000003);
    private static readonly CliTypeIdentity RootType = CliTypeIdentity.Named(Assembly, "Fixture", "Root", false);
    private static readonly FieldDefinitionModel[] All = [Field(0x04000001, Derived), Field(0x04000002, Middle), Field(0x04000003, Root)];

    private static readonly BaseConstructedFieldReader Reader = new(new Fields(), new Chains());

    // The constructor of the type between was inlined into the caller, so nothing the call runs sets its fields.
    [Theory]
    [InlineData("Middle", 1, 2)]
    [InlineData("Root", 2)]
    public void ACallSetsTheFieldsOfItsTypeAndThatTypesBases(string type, params int[] set) => Assert.Equal(
        set, Reader.Read(Constructor(type), All.Select(static field => field.Key)).Select(static key => Array.FindIndex(All, field => field.Key == key)));

    [Fact]
    public void AMissingArgumentFails()
    {
        Assert.Throws<ArgumentNullException>(() => Reader.Read(null!, []));
        Assert.Throws<ArgumentNullException>(() => Reader.Read(Constructor("Root"), null!));
    }

    private static FieldDefinitionModel Field(int token, EntityKey owner) =>
        new(new(Assembly, token), owner, "field", CliValueKind.ManagedReference, false);

    private static MethodInstanceModel Constructor(string type)
    {
        var signature = new MethodSignatureModel(Void, []);
        return new(new MethodDefinitionModel(new(Assembly, 0x06000100), type == "Root" ? Root : Middle, ".ctor", false, signature, 1),
            CliTypeIdentity.Named(Assembly, "Fixture", type, false), [], signature);
    }

    private sealed class Fields : IFieldRepository
    {
        public FieldDefinitionModel GetField(EntityKey key) => All.Single(field => field.Key == key);
    }

    private sealed class Chains : IBaseTypeChainReader
    {
        public IEnumerable<EntityKey> Read(CliTypeIdentity type) => type == RootType ? [Root] : [Middle, Root];
    }
}
