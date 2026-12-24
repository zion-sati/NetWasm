// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static SoleAllocatedTypeFixtures;

// The one type the program allocates that each static type admits, where exactly one is.
public sealed class SoleAllocatedTypeResolverTests
{
    private static readonly CliTypeIdentity Static = Named("Static");
    private static readonly CliTypeIdentity OtherStatic = Named("OtherStatic");
    private static readonly CliTypeIdentity ThirdStatic = Named("ThirdStatic");
    private static readonly CliTypeIdentity First = Named("First");
    private static readonly CliTypeIdentity Second = Named("Second");

    [Fact]
    public void ConstructorAndMethodRejectMissingArguments()
    {
        Assert.Throws<ArgumentNullException>(() => new SoleAllocatedTypeResolver(null!, new UnboundedKeys()));
        Assert.Throws<ArgumentNullException>(() => new SoleAllocatedTypeResolver(new EveryTypeCompatible(), null!));
        Assert.Throws<ArgumentNullException>(() =>
            new SoleAllocatedTypeResolver(new EveryTypeCompatible(), new UnboundedKeys()).Resolve(null!, []));
    }

    [Fact]
    public void NoStaticTypesHaveNoAnswers() =>
        Assert.Empty(Resolver(new EveryTypeCompatible()).Resolve(Program(Trivial()) with { AllocatedTypes = [First] }, []));

    [Fact]
    public void AStaticTypeAdmittingOneAllocatedTypeIsAnsweredWithIt() =>
        Assert.Equal([First], Resolver(new EveryTypeCompatible()).Resolve(Program(Trivial()) with { AllocatedTypes = [First] }, [Static]));

    [Fact]
    public void AStaticTypeAdmittingNoAllocatedTypeHasNoAnswer() =>
        Assert.Equal([null], Resolver(new PairsAssignable([])).Resolve(Program(Trivial()) with { AllocatedTypes = [First] }, [Static]));

    [Fact]
    public void AStaticTypeAdmittingTwoAllocatedTypesHasNoAnswer() =>
        Assert.Equal([null], Resolver(new EveryTypeCompatible()).Resolve(Program(Trivial()) with { AllocatedTypes = [First, Second] }, [Static]));

    // Each static type is answered for its own position, against only the types assignable to it.
    [Fact]
    public void EachStaticTypeIsAnsweredForItsOwnPosition()
    {
        var classifier = new PairsAssignable([(First, Static), (Second, ThirdStatic)]);

        var answers = Resolver(classifier).Resolve(
            Program(Trivial()) with { AllocatedTypes = [First, Second] }, [Static, OtherStatic, ThirdStatic]);

        Assert.Equal([First, null, Second], answers);
    }

    // An object made without running its constructor is as allocated as any other, and a type listed twice is one type.
    [Fact]
    public void UninitializedObjectTypesAreAllocatedAndATypeListedTwiceIsOne()
    {
        var program = Program(Trivial()) with { AllocatedTypes = [First], UninitializedObjectTypes = [First, Second] };

        Assert.Equal([null], Resolver(new EveryTypeCompatible()).Resolve(program, [Static]));
        Assert.Equal([First], Resolver(new PairsAssignable([(First, Static)])).Resolve(program, [Static]));
    }

    // A shared array's GetType answers its element's array type, not the shared type's, so the shared type names nothing.
    [Fact]
    public void ASharedArrayIsNeverTheAnswer()
    {
        var shared = CliTypeIdentity.SzArray(Named("SharedArrayElement"));
        var element = CliTypeIdentity.Named(new AssemblyIdentity("Shared"), "System", "SharedArrayElement", false);
        var sharedArray = CliTypeIdentity.SzArray(element);

        var answers = Resolver(new EveryTypeCompatible()).Resolve(Program(Trivial()) with { AllocatedTypes = [sharedArray] }, [Static]);
        var ordinary = Resolver(new EveryTypeCompatible()).Resolve(Program(Trivial()) with { AllocatedTypes = [shared] }, [Static]);

        Assert.Equal([null], answers);
        Assert.Equal([shared], ordinary);
    }

    // Only the allocated types filed under the static type's relationship key are asked about.
    [Fact]
    public void OnlyTheAllocatedTypesTheStaticTypesKeyAdmitsAreClassified()
    {
        var keys = new NamedKeys(new()
        {
            [First] = new("first", new HashSet<string> { "first", "static" }, false),
            [Second] = new("second", new HashSet<string> { "second" }, false),
        });
        var classified = new List<CliTypeIdentity>();

        var answers = new SoleAllocatedTypeResolver(new Recording(classified), keys)
            .Resolve(Program(Trivial()) with { AllocatedTypes = [Second, First] }, [Static]);

        Assert.Equal([First], answers);
        Assert.Equal([First], classified);
    }

    private static SoleAllocatedTypeResolver Resolver(ITypeRelationshipClassifier classifier) => new(classifier, new UnboundedKeys());

    private sealed class Recording(List<CliTypeIdentity> classified) : ITypeRelationshipClassifier
    {
        public TypeRelationship Classify(CliTypeIdentity candidate, CliTypeIdentity target)
        {
            lock (classified) classified.Add(candidate);
            return new(TypeRelationshipCharacteristics.Hierarchy);
        }
    }
}
