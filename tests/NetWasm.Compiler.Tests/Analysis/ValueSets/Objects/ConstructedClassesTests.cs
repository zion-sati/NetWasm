// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.ValueSets.FieldValues;
using NetWasm.Compiler.Analysis.ValueSets.Objects;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.ValueSets.Objects;

// The classes an object of which exists only once running code made one.
public sealed class ConstructedClassesTests
{
    private static readonly EntityKey Class = new(new("Classes"), 0x02000001);

    [Theory]
    [InlineData(true, false, false, true)]
    // A struct, or a class native code may fill.
    [InlineData(false, false, false, false)]
    // An object is made without a constructor.
    [InlineData(true, true, false, false)]
    // The base of a type the runtime builds.
    [InlineData(true, false, true, false)]
    public void AClassIsOneWhenNothingElseMakesItsObjects(bool constructorsBuild, bool withoutConstructor, bool runtimeBuilds, bool expected)
    {
        var facts = new Facts(constructorsBuild, withoutConstructor, runtimeBuilds);
        Assert.Equal(expected, new ConstructedClassFinder(facts, facts, facts).Find(ValidationTestData.Program()).Contains(Class));
    }

    [Fact]
    public void NoClassIsOneWhereTheObjectsAreNotFollowed() =>
        Assert.False(new UnfollowedClassFinder().Find(ValidationTestData.Program()).Contains(Class));

    [Fact]
    public void TheProgramAndTheCollaboratorsAreRequired()
    {
        var facts = new Facts(true, false, false);
        var none = new HashSet<EntityKey>();
        Assert.Throws<ArgumentNullException>("program", () => new UnfollowedClassFinder().Find(null!));
        Assert.Throws<ArgumentNullException>("program", () => new ConstructedClassFinder(facts, facts, facts).Find(null!));
        Assert.Throws<ArgumentNullException>("unconstructed", () => new ConstructedClassFinder(null!, facts, facts));
        Assert.Throws<ArgumentNullException>("built", () => new ConstructedClassFinder(facts, null!, facts));
        Assert.Throws<ArgumentNullException>("classes", () => new ConstructedClassFinder(facts, facts, null!));
        Assert.Throws<ArgumentNullException>("unconstructed", () => new ConstructedClasses(null!, facts, facts));
        Assert.Throws<ArgumentNullException>("built", () => new ConstructedClasses(none, null!, facts));
        Assert.Throws<ArgumentNullException>("classes", () => new ConstructedClasses(none, facts, null!));
    }

    private sealed class Facts(bool constructorsBuild, bool withoutConstructor, bool runtimeBuilds)
        : IUnconstructedTypeFinder, IBuiltWithoutILBaseTypes, IConstructorBuiltClassClassifier
    {
        public IReadOnlySet<EntityKey> Find(ReachableProgram program) => withoutConstructor ? new HashSet<EntityKey> { Class } : [];

        public bool Contains(EntityKey type) => runtimeBuilds;

        public bool Classify(EntityKey type) => constructorsBuild;
    }
}
