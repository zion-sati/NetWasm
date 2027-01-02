// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.TypeFacts;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using static NetWasm.Compiler.Tests.Analysis.TypeFacts.TypeFactTestKit;

namespace NetWasm.Compiler.Tests.Analysis.TypeFacts;

public sealed class DynamicCastableClassifierTests
{
    private static readonly CliTypeIdentity Castable = Class("Castable"), Asked = Class("Asked");

    [Fact]
    public void ATypeThatImplementsTheInterfaceIsCastable()
    {
        var classifier = new DynamicCastableClassifier(new Types(), new Types(), new Relations((Asked, Castable)));

        Assert.True(classifier.IsCastable(Asked));
        Assert.False(classifier.IsCastable(Class("Plain")));
        Assert.Throws<ArgumentNullException>(() => classifier.IsCastable(null!));
    }

    [Fact]
    public void ItsServicesAreRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new DynamicCastableClassifier(null!, new Types(), new Relations()));
        Assert.Throws<ArgumentNullException>(() => new DynamicCastableClassifier(new Types(), null!, new Relations()));
        Assert.Throws<ArgumentNullException>(() => new DynamicCastableClassifier(new Types(), new Types(), null!));
    }

    [Fact]
    public void AProgramThatDeclaresTheInterfaceLooksItUp()
    {
        var other = new TypeDefinitionModel(new(Library, 0x02000078), "System", "Object", false, [], []);

        var classifier = TypeFactRuleFactory.Castables([other, Types.Declared], new Types(), new Types(), new Definitions(), new Relations((Asked, Castable)));

        Assert.True(classifier.IsCastable(Asked));
        Assert.False(classifier.IsCastable(Class("Plain")));
    }

    [Fact]
    public void NothingIsCastableInAProgramWithoutTheInterface()
    {
        var classifier = TypeFactRuleFactory.Castables([], new Types(), new Types(), new Definitions(), new Relations((Asked, Castable)));

        Assert.False(classifier.IsCastable(Asked));
        Assert.Throws<ArgumentNullException>(() => classifier.IsCastable(null!));
    }

    private sealed class Types : ITypeFinder, ITypeIdentityResolver
    {
        private static readonly EntityKey Key = new(Library, 0x02000077);

        public static readonly TypeDefinitionModel Declared =
            new(Key, "System.Runtime.InteropServices", "IDynamicInterfaceCastable", false, [], []);

        public TypeDefinitionModel FindType(string fullName, string feature) => fullName == DynamicCastableClassifier.CastableType
            ? Declared
            : throw new InvalidOperationException(fullName);

        public CliTypeIdentity GetTypeIdentity(EntityKey type) => type == Key ? Castable : throw new InvalidOperationException();
    }
}
