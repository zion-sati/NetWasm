// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.FreshObjects;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.FreshObjects;

using static ObjectReplacementFixtures;

public sealed class FreshFieldReadClassifierTests
{
    // Fields by the owner given, a constructor that can be followed or not, and the classes of the object it makes.
    private sealed class Facts(EntityKey owner, bool followed, params EntityKey[] classes) : IAccessedFieldReader, IFollowedConstructorReader, IBaseTypeChainReader
    {
        public int Constructors { get; private set; }

        AccessedField IAccessedFieldReader.Read(CilInstruction instruction) => new(First.Definition.Key, First.FieldType, owner);

        ImmutableArray<ConstructorFieldStore>? IFollowedConstructorReader.Read(MethodInstanceModel constructor)
        {
            Constructors++;
            return followed ? [] : null;
        }

        IEnumerable<EntityKey> IBaseTypeChainReader.Read(CliTypeIdentity type) => classes;
    }

    private static bool Classify(CilMethodBody body, Facts facts) =>
        new FreshFieldReadClassifier(facts, new OperandMethodResolver(), facts, facts).Classify(body);

    private static CilBuilder Made() => new CilBuilder().New(0);

    private static CilMethodBody Reading(CilBuilder code) => Body(code.Load(0).Access(CilOperation.LoadField, First).Op(CilOperation.Pop).Return());

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    public void AReadOfAFieldTheFollowedObjectHasCounts(bool followed, bool related, bool expected) =>
        Assert.Equal(expected, Classify(Reading(Made()), new Facts(related ? PairKey : PointKey, followed, new(PairKey.Assembly, 0x02000009), PairKey)));

    [Fact]
    public void ABodyThatMakesOrReadsNothingDoesNot()
    {
        var facts = new Facts(PairKey, followed: true, PairKey);

        Assert.False(Classify(Body(Made().Return()), facts));
        Assert.False(Classify(Reading(new CilBuilder()), facts));
        Assert.Equal(0, facts.Constructors);
    }

    [Fact]
    public void AConstructorThatIsNotKnownDoesNot() =>
        Assert.False(Classify(Reading(new CilBuilder().Op(CilOperation.NewObject).Local(CilOperation.StoreLocal, 0)), new Facts(PairKey, followed: true, PairKey)));

    [Fact]
    public void MissingArgumentsAreRefused()
    {
        var (facts, calls) = (new Facts(PairKey, followed: true), new OperandMethodResolver());
        Assert.Throws<ArgumentNullException>(() => new FreshFieldReadClassifier(null!, calls, facts, facts));
        Assert.Throws<ArgumentNullException>(() => new FreshFieldReadClassifier(facts, null!, facts, facts));
        Assert.Throws<ArgumentNullException>(() => new FreshFieldReadClassifier(facts, calls, null!, facts));
        Assert.Throws<ArgumentNullException>(() => new FreshFieldReadClassifier(facts, calls, facts, null!));
        Assert.Throws<ArgumentNullException>(() => new FreshFieldReadClassifier(facts, calls, facts, facts).Classify(null!));
    }
}
