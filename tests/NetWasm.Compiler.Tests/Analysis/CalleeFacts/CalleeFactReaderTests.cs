// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.CalleeFacts;
using NetWasm.Compiler.Analysis.CompositeFormats;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.GenericCycles;
using NetWasm.Compiler.Analysis.LibraryMessages;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;

namespace NetWasm.Compiler.Tests.Analysis.CalleeFacts;

using static Constants.ConstantRewriteTestSupport;

public sealed class CalleeFactReaderTests
{
    private static readonly MethodInstanceModel Plain = Method();
    private static readonly MethodInstanceModel Initializer = Plain with { Definition = Plain.Definition with { Name = ".cctor" } };
    private static readonly MethodInstanceModel Generic = Plain with { MethodArguments = [Owner] };
    private static readonly MethodInstanceModel Accessor = Plain with { Definition = Plain.Definition with { Signature = MethodSignatureModel.Create(CliValueKind.ManagedReference) } };

    [Fact]
    public void OnlyAMethodThatNeverReturnsSaysSo()
    {
        Assert.Null(new NonReturningFactReader(Fake<IReturningMethodClassifier>(true)).Read(Plain));
        Assert.Equal("never returns", new NonReturningFactReader(Fake<IReturningMethodClassifier>(false)).Read(Plain));
    }

    [Fact]
    public void AConstantStringIsTheFact()
    {
        Assert.Equal("text", new ConstantStringFactReader(Fake<IConstantStringMethodReader>("text")).Read(Plain));
        Assert.Null(new ConstantStringFactReader(Fake<IConstantStringMethodReader>(null)).Read(Plain));
    }

    [Fact]
    public void ALookupIsToldByWhatItReturns()
    {
        Assert.Equal("its key", Lookup(new(true, null)));
        Assert.Equal(Owner.CanonicalName, Lookup(new(false, Owner)));
        Assert.Null(Lookup(default));

        static string? Lookup(LookupKind kind) => new LookupFactReader(Fake<ILookupKindReader>(kind)).Read(Plain);
    }

    // Only a method without parameters is one a lookup takes its table from.
    [Fact]
    public void AResourceTableIsTheFact()
    {
        var reader = new ResourceTableFactReader(Fake<IResourceManagerTableReader>(Owner));
        Assert.Equal(Owner.CanonicalName, reader.Read(Accessor));
        Assert.Null(reader.Read(Plain));
        Assert.Null(new ResourceTableFactReader(Fake<IResourceManagerTableReader>(null)).Read(Accessor));
    }

    [Fact]
    public void AFormatCallIsToldByItsShape()
    {
        string? Read(CompositeFormatCall? call) => new CompositeFormatFactReader(EmissionFixtures.Fake<ICompositeFormatCallResolver>((_, arguments) =>
            ((CilInstruction)arguments[0]!).Operand is CilOperand.MethodInstance { Value: var called } && called == Plain ? call : throw new InvalidOperationException())).Read(Plain);

        Assert.Null(Read(null));
        Assert.Equal(4, new[] { Read(new(1, false)), Read(new(2, false)), Read(new(1, true)), Read(new(1, false, Keys: true)) }.Distinct().Count());
    }

    [Fact]
    public void AComparisonIsToldByItsAnswer()
    {
        Assert.Equal("Equal", new ReferenceComparisonFactReader(Fake<IPureReferenceComparisonClassifier>(ReferenceComparison.Equal)).Read(Plain));
        Assert.Null(new ReferenceComparisonFactReader(Fake<IPureReferenceComparisonClassifier>(null)).Read(Plain));
    }

    [Fact]
    public void AnInitializerWithoutEffectSaysSo()
    {
        var none = new EffectFreeInitializerFactReader(Fake<IEffectFreeTypeInitializerClassifier>(true));
        Assert.Equal("no effect", none.Read(Initializer));
        Assert.Null(none.Read(Plain));
        Assert.Null(new EffectFreeInitializerFactReader(Fake<IEffectFreeTypeInitializerClassifier>(false)).Read(Initializer));
    }

    [Fact]
    public void AGenericMethodSaysWhichParametersItNames()
    {
        var reader = new NamedParameterFactReader(Fake<INamedParameterReader>(ImmutableArray.Create(true, false)));
        Assert.Equal("10", reader.Read(Generic));
        Assert.Null(reader.Read(Plain));
        Assert.Null(new NamedParameterFactReader(Fake<INamedParameterReader>(null)).Read(Generic));
    }

    [Fact]
    public void AVectorAnswerIsTheFact()
    {
        Assert.Equal("1", new AcceleratedVectorFactReader(Fake<IAcceleratedVectorAnswerReader>(1)).Read(Plain));
        Assert.Null(new AcceleratedVectorFactReader(Fake<IAcceleratedVectorAnswerReader>(null)).Read(Plain));
    }

    // Every part of what a static constructor stores counts, and no text reads as another field's store.
    [Fact]
    public void AStaticConstructorIsToldByItsStores()
    {
        var number = new StoredConstant(CliValueKind.I4, 5, 0);
        var text = new StoredConstant(CliValueKind.ManagedReference, 0, 0, "a");
        string?[] facts =
        [
            Stored([]), Stores([], complete: false).Read(Initializer), Stores([(1, number)], complete: false).Read(Initializer), Stored([(1, number)]), Stored([(2, number)]), Stored([(1, number with { Integer = 6 })]),
            Stored([(1, number with { Kind = CliValueKind.I8 })]), Stored([(1, number with { Real = -0.0 })]),
            Stored([(1, text)]), Stored([(1, text with { Literal = null })]), Stored([(1, text with { Literal = "" })]),
            Stored([(1, text), (2, text)]), Stored([(1, text with { Literal = "a\n04000002 ManagedReference 0 0 1 a" })]),
            Stores([], complete: false, held: 4, zero: [1]).Read(Initializer), Stores([], complete: false, held: 4, zero: [1, 2]).Read(Initializer),
        ];

        Assert.Equal(facts.Length, facts.Distinct().Count());
        Assert.Equal(Stored([(1, number), (2, text)], 4, 3), Stored([(2, text), (1, number)], 3, 4));
        // Where every store is known, a field without one is zero.
        Assert.Equal(Stored([]), Stored([], 1, 2));
        Assert.Null(Stores([]).Read(Plain));

        static string? Stored((int Field, StoredConstant Value)[] constants, params int[] zero) => Stores(constants, true, zero).Read(Initializer);
    }

    // Only the load of a static read-only field becomes the constant (its fields 1 to 4; 5 is not read-only, and 6 is an object's).
    [Fact]
    public void WhatAStaticConstructorStoresInAnotherFieldIsNoFact()
    {
        var number = new StoredConstant(CliValueKind.I4, 5, 0);

        Assert.Equal(Stores([]).Read(Initializer), Stores([(5, number), (6, number)]).Read(Initializer));
        Assert.Null(Stores([(5, number)], held: 0).Read(Initializer));
        Assert.Null(Stores([(5, number)], complete: false, held: 0).Read(Initializer));
    }

    // Where the compiler wrote the constructor, no reader of a constant relies on when it runs, only on the value of each field.
    [Fact]
    public void OnlyAConstructorOfTheUserSaysWhetherItDoesMore()
    {
        var number = new StoredConstant(CliValueKind.I4, 5, 0);
        ConstructorStoreFactReader Own(bool complete, params int[] zero) => Stores([(1, number)], complete, held: 2, user: false, zero: zero);

        Assert.Equal(Own(true).Read(Initializer), Own(false, 2).Read(Initializer));
        Assert.NotEqual(Own(true).Read(Initializer), Own(false).Read(Initializer));
        Assert.NotEqual(Stores([(1, number)], held: 1).Read(Initializer), Stores([(1, number)], complete: false, held: 1).Read(Initializer));
        Assert.Null(Stores([], complete: false, held: 1, user: false).Read(Initializer));
    }

    [Fact]
    public void EachNeedsItsReaderAndAMethod()
    {
        Assert.Throws<ArgumentNullException>("returning", () => new NonReturningFactReader(null!));
        Assert.Throws<ArgumentNullException>("constants", () => new ConstantStringFactReader(null!));
        Assert.Throws<ArgumentNullException>("lookups", () => new LookupFactReader(null!));
        Assert.Throws<ArgumentNullException>("tables", () => new ResourceTableFactReader(null!));
        Assert.Throws<ArgumentNullException>("formats", () => new CompositeFormatFactReader(null!));
        Assert.Throws<ArgumentNullException>("comparisons", () => new ReferenceComparisonFactReader(null!));
        Assert.Throws<ArgumentNullException>("initializers", () => new EffectFreeInitializerFactReader(null!));
        Assert.Throws<ArgumentNullException>("parameters", () => new NamedParameterFactReader(null!));
        Assert.Throws<ArgumentNullException>("vectors", () => new AcceleratedVectorFactReader(null!));
        Assert.Throws<ArgumentNullException>("stores", () => new ConstructorStoreFactReader(null!, Fake<ITypeRepository>(null), ValidationTestData.Fields()));
        Assert.Throws<ArgumentNullException>("types", () => new ConstructorStoreFactReader(Fake<IStaticConstructorStoreReader>(null), null!, ValidationTestData.Fields()));
        Assert.Throws<ArgumentNullException>("fields", () => new ConstructorStoreFactReader(Fake<IStaticConstructorStoreReader>(null), Fake<ITypeRepository>(null), null!));
        ICalleeFactReader[] readers =
        [
            new NonReturningFactReader(Fake<IReturningMethodClassifier>(true)), new ConstantStringFactReader(Fake<IConstantStringMethodReader>(null)),
            new LookupFactReader(Fake<ILookupKindReader>(null)), new ResourceTableFactReader(Fake<IResourceManagerTableReader>(null)),
            new CompositeFormatFactReader(Fake<ICompositeFormatCallResolver>(null)), new ReferenceComparisonFactReader(Fake<IPureReferenceComparisonClassifier>(null)),
            new EffectFreeInitializerFactReader(Fake<IEffectFreeTypeInitializerClassifier>(true)), new NamedParameterFactReader(Fake<INamedParameterReader>(null)),
            new AcceleratedVectorFactReader(Fake<IAcceleratedVectorAnswerReader>(null)), Stores([]),
        ];
        Assert.All(readers, static reader => Assert.Throws<ArgumentNullException>("method", () => reader.Read(null!)));
    }

    private static ConstructorStoreFactReader Stores((int Field, StoredConstant Value)[] constants, bool complete, params int[] zero) => Stores(constants, complete, 4, true, zero);

    private static ConstructorStoreFactReader Stores((int Field, StoredConstant Value)[] constants, bool complete = true, int held = 4, bool user = true, int[]? zero = null) => new(
        Fake<IStaticConstructorStoreReader>(new StaticConstructorStores(constants.ToDictionary(static store => Field(store.Field), static store => store.Value),
            (zero ?? []).Select(Field).ToHashSet(), complete)),
        Fake<ITypeRepository>(new TypeDefinitionModel(TypeKey, "Fixture", "Helpers", false, [.. Enumerable.Range(1, 6).Select(Field)], []) { IsBeforeFieldInit = !user }),
        EmissionFixtures.Fake<IFieldRepository>((_, given) => (EntityKey)given![0]! is var field ? new FieldDefinitionModel(field, TypeKey, "Value", CliValueKind.I4, field != Field(6))
        { IsInitOnly = field == Field(6) || field.MetadataToken <= Field(held).MetadataToken } : null));

    private static EntityKey Field(int row) => new(Assembly, 0x04000000 + row);

    private static T Fake<T>(object? answer) where T : class => EmissionFixtures.Fake<T>((_, _) => answer);
}
