// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.TypeFacts;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using static NetWasm.Compiler.Tests.Analysis.TypeFacts.TypeFactTestKit;

namespace NetWasm.Compiler.Tests.Analysis.TypeFacts;

// An interface is castable where the program declares a castable class; anything else is what the inner classifier says.
public sealed class InterfaceCastableClassifierTests
{
    private static readonly CliTypeIdentity Castable = Class("Castable"), Plain = Class("Plain"), Asked = Class("IAsked");

    [Fact]
    public void AnInterfaceIsCastableWhereACastableClassIsDeclared()
    {
        Assert.True(Classifier(Definition(1), Definition(2)).IsCastable(Asked));
        Assert.True(Classifier(Definition(1), Definition(2)).IsCastable(Generic("IAskedOf", Plain)));
        Assert.False(Classifier(Definition(1)).IsCastable(Asked));
        Assert.False(Classifier(Definition(2) with { IsInterface = true }).IsCastable(Asked));
        Assert.False(Classifier(Definition(2) with { IsValueType = true }).IsCastable(Asked));
    }

    [Fact]
    public void AnythingElseIsAskedOfTheInnerClassifier()
    {
        var classifier = Classifier(Definition(2));

        Assert.True(classifier.IsCastable(Castable));
        Assert.False(classifier.IsCastable(Plain));
        Assert.False(classifier.IsCastable(CliTypeIdentity.SzArray(Asked)));
    }

    [Fact]
    public void ItsServicesAndTheTypeAreRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new InterfaceCastableClassifier(null!, [], new Definitions(), new Identities()));
        Assert.Throws<ArgumentNullException>(() => new InterfaceCastableClassifier(new Classes(), [], null!, new Identities()));
        Assert.Throws<ArgumentNullException>(() => new InterfaceCastableClassifier(new Classes(), [], new Definitions(), null!));
        Assert.Throws<ArgumentNullException>(() => Classifier().IsCastable(null!));
    }

    private static InterfaceCastableClassifier Classifier(params TypeDefinitionModel[] declared) => new(new Classes(), [.. declared],
        new Definitions(("IAsked", Interface), ("IAskedOf", Interface)), new Identities());

    // 1 is Plain and 2 Castable.
    private static TypeDefinitionModel Definition(int row) => new(new EntityKey(Library, 0x02000000 + row), "Test", "Declared", false, [], []);

    private sealed class Identities : ITypeIdentityResolver
    {
        public CliTypeIdentity GetTypeIdentity(EntityKey type) => type.MetadataToken == 0x02000001 ? Plain : Castable;
    }

    private sealed class Classes : IDynamicCastableClassifier
    {
        public bool IsCastable(CliTypeIdentity type) => type == Castable;
    }
}
