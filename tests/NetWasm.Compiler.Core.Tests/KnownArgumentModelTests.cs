// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Globalization;

namespace NetWasm.Compiler.Core.Tests;

// A known-argument copy is its method's instance with the fixed values in its identity: the values name the copy, so two
// copies over the same values are one, and copies over different values, or the method itself, are different methods.
public sealed class KnownArgumentModelTests
{
    private static readonly AssemblyIdentity Fixture = new("KnownArguments");
    private static readonly CliTypeIdentity Square = CliTypeIdentity.Named(Fixture, "Shapes", "Square", false);
    private static readonly CliTypeIdentity Holder = CliTypeIdentity.Named(Fixture, "Shapes", "Holder", false);
    private static readonly MethodDefinitionModel Definition = new(new(Fixture, 0x06000010), new(Fixture, 0x02000002), "Total", true,
        MethodSignatureModel.Create(CliValueKind.I4, CliValueKind.ManagedReference, CliValueKind.ManagedReference), 0x2050);

    [Fact]
    public void ValuesNameTheirKindAndClass()
    {
        var exact = new KnownExactObject(Square);

        Assert.Equal((KnownValueKind.Null, "null"), (KnownNull.Instance.Kind, KnownNull.Instance.CanonicalText));
        Assert.Null(KnownNull.Instance.ExactType);
        Assert.Equal((KnownValueKind.ExactObject, $"exact:{Square.CanonicalName}", Square), (exact.Kind, exact.CanonicalText, exact.ExactType));
        Assert.Equal(exact, new KnownExactObject(Square));
        Assert.Throws<ArgumentNullException>(() => new KnownExactObject(null!));
    }

    // A value that may be null has a class only where it is an object, so none to call through.
    [Fact]
    public void AnObjectOrNullIsNamedByItsClass()
    {
        var maybe = new KnownObjectOrNull(Square);

        Assert.Equal((KnownValueKind.ObjectOrNull, $"exactOrNull:{Square.CanonicalName}", Square), (maybe.Kind, maybe.CanonicalText, maybe.Type));
        Assert.Null(maybe.ExactType);
        Assert.Equal(maybe, new KnownObjectOrNull(Square));
        Assert.NotEqual(maybe, new KnownObjectOrNull(Holder));
        Assert.Throws<ArgumentNullException>(() => new KnownObjectOrNull(null!));
    }

    // Known answers are named by the tests and what each gives, in one order; they are no object of a known class.
    [Fact]
    public void KnownAnswersAreNamedByTheirTests()
    {
        var answers = new KnownTypeAnswers([new(Square, true), new(Holder, false)]);

        Assert.Equal((KnownValueKind.TypeAnswers, $"tests:-{Holder.CanonicalName},+{Square.CanonicalName}"), (answers.Kind, answers.CanonicalText));
        Assert.Null(answers.ExactType);
        Assert.Equal((true, false, null), (answers.AnswerOf(Square), answers.AnswerOf(Holder),
            answers.AnswerOf(CliTypeIdentity.Named(Fixture, "Shapes", "Circle", false))));
        var same = new KnownTypeAnswers([new(Holder, false), new(Square, true)]);
        Assert.Equal((answers, answers.GetHashCode()), (same, same.GetHashCode()));
        Assert.NotEqual(answers, new KnownTypeAnswers([new(Holder, true), new(Square, true)]));
        Assert.False(answers.Equals((KnownTypeAnswers?)null));
        Assert.Throws<ArgumentNullException>(() => new KnownTypeAnswers(null!));
        Assert.Throws<ArgumentException>(() => new KnownTypeAnswers([]));
        Assert.Throws<ArgumentNullException>(() => answers.AnswerOf(null!));
    }

    // An int32 is named by its value in invariant digits, whatever the culture, and has no class.
    [Fact]
    public void AnInt32IsNamedByItsValue()
    {
        var culture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("sv-SE");
            var constant = new KnownInt32(-3);

            Assert.Equal((KnownValueKind.Constant, "i4:-3"), (constant.Kind, constant.CanonicalText));
            Assert.Null(constant.ExactType);
            Assert.Equal(constant, new KnownInt32(-3));
            Assert.NotEqual(constant, new KnownInt32(3));
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    // A delegate is named by its exact type and its method, and binds the method itself, never a copy of it.
    [Fact]
    public void ADelegateIsNamedByItsTypeAndMethod()
    {
        var comparison = CliTypeIdentity.Named(Fixture, "Shapes", "Compare", false);
        var method = new MethodInstanceModel(Definition, Holder, [], Definition.Signature);
        var bound = new KnownDelegateObject(comparison, method);

        Assert.Equal((KnownValueKind.Delegate, $"delegate:{comparison.CanonicalName}:{method.CanonicalName}", comparison),
            (bound.Kind, bound.CanonicalText, bound.ExactType));
        Assert.Equal(bound, new KnownDelegateObject(comparison, method with { }));
        Assert.Equal(bound.GetHashCode(), new KnownDelegateObject(comparison, method with { }).GetHashCode());
        Assert.NotEqual(bound, new KnownDelegateObject(Square, method));
        Assert.NotEqual(bound, new KnownDelegateObject(comparison, method with { DeclaringType = Square }));
        Assert.False(bound.Equals(null));
        Assert.Throws<ArgumentException>(() => new KnownDelegateObject(comparison,
            method with { KnownArguments = KnownArgumentSet.Of([new(0, KnownNull.Instance)]) }));
        Assert.Throws<ArgumentNullException>(() => new KnownDelegateObject(null!, method));
        Assert.Throws<ArgumentNullException>(() => new KnownDelegateObject(comparison, null!));
    }

    [Fact]
    public void ASetOrdersItsArgumentsAndIsComparedByThem()
    {
        var exact = new KnownExactObject(Square);
        var set = KnownArgumentSet.Of([new(2, exact), new(0, KnownNull.Instance)]);

        Assert.Equal([0, 2], set.Arguments.Select(static argument => argument.Index));
        Assert.Equal($"[0=null;2=exact:{Square.CanonicalName}]", set.CanonicalText);
        Assert.Equal(set.CanonicalText, set.ToString());
        Assert.Same(KnownNull.Instance, set.ValueOf(0));
        Assert.Equal(exact, set.ValueOf(2));
        Assert.Null(set.ValueOf(1));
        var same = KnownArgumentSet.Of([new(0, KnownNull.Instance), new(2, new KnownExactObject(Square))]);
        Assert.True(set.Equals(same));
        Assert.True(set.Equals((object)same));
        Assert.Equal(set.GetHashCode(), same.GetHashCode());
        Assert.False(set.Equals(KnownArgumentSet.Of([new(0, KnownNull.Instance)])));
        Assert.False(set.Equals(null));
        Assert.False(set.Equals((object)"[0=null]"));
    }

    [Fact]
    public void ASetRejectsWhatNamesNoCopy()
    {
        Assert.Throws<ArgumentNullException>(() => KnownArgumentSet.Of(null!));
        Assert.Throws<ArgumentException>(() => KnownArgumentSet.Of([]));
        Assert.Throws<ArgumentNullException>(() => KnownArgumentSet.Of([new(0, null!)]));
        Assert.Throws<ArgumentOutOfRangeException>(() => KnownArgumentSet.Of([new(-1, KnownNull.Instance)]));
        Assert.Throws<ArgumentException>(() => KnownArgumentSet.Of([new(1, KnownNull.Instance), new(1, new KnownExactObject(Square))]));
    }

    // System.Object's constructor named as a class's own is no method of the class's, so it has a name of its own.
    [Fact]
    public void AMethodThatOnlyCreatesAnObjectIsAConstructedMethodOfItsOwnName()
    {
        var method = new MethodInstanceModel(Definition, Holder, [], Definition.Signature);
        var creation = method with { CreatesOnly = true };

        Assert.True(creation.IsConstructed);
        Assert.Equal(method.CanonicalName + "[created]", creation.CanonicalName);
        Assert.True((creation with { DeclaringType = Square }).CreatesOnly);
        Assert.NotEqual(method, creation);
        Assert.False(creation.HasEquivalentDescriptorFacts(method));
    }

    [Fact]
    public void ACopyIsAConstructedMethodNamedByItsValues()
    {
        var method = new MethodInstanceModel(Definition, Holder, [], Definition.Signature);
        var copy = method with { KnownArguments = KnownArgumentSet.Of([new(1, KnownNull.Instance)]) };
        var other = method with { KnownArguments = KnownArgumentSet.Of([new(1, new KnownExactObject(Square))]) };

        Assert.False(method.IsConstructed);
        Assert.True(copy.IsConstructed);
        Assert.Same(method, method.WithoutKnownArguments());
        Assert.Equal((method.CanonicalName, false),
            (copy.WithoutKnownArguments().CanonicalName, copy.WithoutKnownArguments().IsConstructed));
        // A method prints without recursing into itself, as a diagnostic that names it does.
        Assert.Contains("Total", method.ToString(), StringComparison.Ordinal);
        Assert.Contains("Total", copy.ToString(), StringComparison.Ordinal);
        Assert.Equal(method.CanonicalName + "[1=null]", copy.CanonicalName);
        Assert.NotEqual(copy.CanonicalName, other.CanonicalName);
        // A copy made from a copy keeps its values, and its own name.
        var renamed = copy with { DeclaringType = Square };
        Assert.Equal(copy.KnownArguments, renamed.KnownArguments);
        Assert.EndsWith("[1=null]", renamed.CanonicalName, StringComparison.Ordinal);
        Assert.True(copy.HasEquivalentDescriptorFacts(method with { KnownArguments = KnownArgumentSet.Of([new(1, KnownNull.Instance)]) }));
        Assert.False(copy.HasEquivalentDescriptorFacts(other));
        Assert.False(copy.HasEquivalentDescriptorFacts(method));
        Assert.False(method.HasEquivalentDescriptorFacts(copy));
    }

    [Fact]
    public void ACopysLoopTwinKeepsItsValues()
    {
        var copy = new MethodInstanceModel(Definition, Holder, [], Definition.Signature)
        {
            KnownArguments = KnownArgumentSet.Of([new(0, new KnownExactObject(Square))]),
        };

        var twin = LoopTwins.Of(copy);
        var original = LoopTwins.Original(new Methods(Definition), twin);

        Assert.Equal(copy.KnownArguments, twin.KnownArguments);
        Assert.Equal(copy.CanonicalName, original.CanonicalName);
    }

    private sealed class Methods(MethodDefinitionModel method) : IMethodRepository
    {
        public MethodDefinitionModel GetMethod(EntityKey key) => key == method.Key ? method : throw new KeyNotFoundException();
    }
}
