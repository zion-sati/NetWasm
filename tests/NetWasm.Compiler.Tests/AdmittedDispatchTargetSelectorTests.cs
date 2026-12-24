// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

public sealed class AdmittedDispatchTargetSelectorTests
{
    private static readonly AssemblyIdentity Assembly = new("Tests");

    private readonly AdmittedDispatchTargetSelector _selector = new();

    [Fact]
    public void RejectsMissingArguments()
    {
        Assert.Throws<ArgumentNullException>(() => _selector.Select(null!, []));
        Assert.Throws<ArgumentNullException>(() => _selector.Select([], null!));
    }

    // An admission keeps its use's targets whose receiver it admitted, in the use's order, whether it looks its
    // receivers up (fewer than the targets) or filters the targets (as many or more, or a set comparing otherwise).
    [Fact]
    public void EachAdmissionKeepsItsReceiversTargetsInTheUsesOrder()
    {
        var (dog, cat, bird, fish) = (Type("Dog"), Type("Cat"), Type("Bird"), Type("Fish"));
        ImmutableArray<DispatchTargetModel> animals =
            [Target(dog, "Speak"), Target(cat, "Speak"), Target(bird, "Speak"), Target(dog, "Fetch"), Target(cat, "Purr")];
        ImmutableArray<DispatchTargetModel> pets = [Target(dog, "Sit")];
        var compared = ImmutableHashSet.Create<CliTypeIdentity>(new DelegatingComparer(), cat, dog);
        (int Use, ImmutableHashSet<CliTypeIdentity> Receivers)[] admissions =
        [
            (0, [cat, dog, fish]),
            (0, [bird]),
            (1, [dog, cat]),
            (0, [dog, cat, bird, fish, Type("Ant"), Type("Bee")]),
            (0, compared),
            (0, []),
        ];

        var admitted = _selector.Select([animals, pets, []], admissions);

        Assert.Equal(6, admitted.Length);
        Assert.Equal([animals[0], animals[1], animals[3], animals[4]], admitted[0]);
        Assert.Equal([animals[2]], admitted[1]);
        Assert.Equal([pets[0]], admitted[2]);
        Assert.Equal(animals, admitted[3]);
        Assert.Equal([animals[0], animals[1], animals[3], animals[4]], admitted[4]);
        Assert.Empty(admitted[5]);
    }

    private static DispatchTargetModel Target(CliTypeIdentity receiver, string name)
    {
        var signature = MethodSignatureModel.Create(CliValueKind.Void);
        var token = name.Length;
        return new(receiver, new MethodInstanceModel(
            new MethodDefinitionModel(new EntityKey(Assembly, token), new EntityKey(Assembly, token + 100), name, false,
                signature, 1)
            { IsVirtual = true },
            receiver, [], signature));
    }

    private static CliTypeIdentity Type(string name) => CliTypeIdentity.Named(Assembly, "Tests", name, isValueType: false);

    private sealed class DelegatingComparer : IEqualityComparer<CliTypeIdentity>
    {
        public bool Equals(CliTypeIdentity? x, CliTypeIdentity? y) => EqualityComparer<CliTypeIdentity>.Default.Equals(x, y);

        public int GetHashCode(CliTypeIdentity obj) => obj.GetHashCode();
    }
}
