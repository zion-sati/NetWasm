// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Core.Tests.Types;

public sealed class StaticFieldInitializationClassifierTests
{
    private static readonly EntityKey Type = new(new AssemblyIdentity("Initialization"), 0x02000001);
    private static readonly EntityKey OtherType = new(Type.Assembly, 0x02000002);
    private static readonly MethodDefinitionModel Method = new(
        new EntityKey(Type.Assembly, 0x06000001), Type, "Read", false,
        MethodSignatureModel.Create(CliValueKind.Void), 1);
    private static readonly FieldDefinitionModel Field = new(
        new EntityKey(Type.Assembly, 0x04000001), Type, "s_value", CliValueKind.I4, true);
    private static readonly FieldDefinitionModel OtherField = new(
        new EntityKey(Type.Assembly, 0x04000002), OtherType, "s_other", CliValueKind.I4, true);
    private static readonly CliTypeIdentity Owner = CliTypeIdentity.Named(Type.Assembly, "", "Owner", false);
    private static readonly CliTypeIdentity Generic = CliTypeIdentity.Named(Type.Assembly, "", "Owner`1", false);
    private static readonly CliTypeIdentity OfInt = CliTypeIdentity.GenericInstantiation(
        Generic, [CliTypeIdentity.Primitive("i4", CliValueKind.I4)]);
    private static readonly CliTypeIdentity OfLong = CliTypeIdentity.GenericInstantiation(
        Generic, [CliTypeIdentity.Primitive("i8", CliValueKind.I8)]);

    // Only an instance method of a precise reference type reading its own
    // type's field finds that type initialized.
    [Theory]
    [InlineData(false, false, false, false, true)]
    [InlineData(true, false, false, false, false)]
    [InlineData(false, true, false, false, false)]
    [InlineData(false, false, true, false, false)]
    [InlineData(false, false, false, true, false)]
    public void TreatsOnlyAPreciseInstanceOwnerAsInitialized(
        bool isStatic, bool isValueType, bool beforeFieldInit, bool otherType, bool expected)
    {
        var classifier = Classifier(isValueType, beforeFieldInit);
        var access = Access(0, CilOperation.LoadStaticField, otherType ? OtherField : Field);

        Assert.Equal(expected, classifier.IsInitializedFor(
            Method with { IsStatic = isStatic }, null, [access], null, access));
    }

    // Two owners have one initialization key exactly when either initializes the other: a type's key drops a
    // non-generic identity and keeps a generic instantiation.
    [Fact]
    public void OwnersShareAnInitializationKeyExactlyWhenEitherInitializesTheOther()
    {
        StaticFieldOwner[] owners =
        [
            new(Type, null), new(Type, Owner), new(Type, OfInt), new(Type, OfLong), new(OtherType, null), new(OtherType, OfInt),
        ];

        foreach (var first in owners)
        {
            foreach (var second in owners)
            {
                Assert.Equal(first.Initializes(second), first.InitializationKey == second.InitializationKey);
            }
        }
        Assert.Equal((Type, (CliTypeIdentity?)null), new StaticFieldOwner(Type, Owner).InitializationKey);
        Assert.Equal((Type, (CliTypeIdentity?)OfInt), new StaticFieldOwner(Type, OfInt).InitializationKey);
    }

    [Fact]
    public void RequiresTheAccessorsOwnInstantiation()
    {
        var classifier = Classifier(isValueType: false, beforeFieldInit: false);
        var ofInt = Access(0, CilOperation.LoadStaticField, Field, OfInt);
        var ofLong = Access(0, CilOperation.LoadStaticField, Field, OfLong);
        var definition = Access(0, CilOperation.LoadStaticField, Field);

        Assert.True(classifier.IsInitializedFor(Method, OfInt, [ofInt], null, ofInt));
        Assert.False(classifier.IsInitializedFor(Method, OfInt, [ofLong], null, ofLong));
        Assert.False(classifier.IsInitializedFor(Method, null, [ofInt], null, ofInt));
        Assert.False(classifier.IsInitializedFor(Method, OfInt, [definition], null, definition));
    }

    // An address taken and discarded at the body's entry checks its type
    // before anything else runs, so the body's other accesses to that type,
    // and to no other, find it initialized.
    [Fact]
    public void TreatsAnEntryAccessAsInitializingItsTypeForTheRestOfTheBody()
    {
        var classifier = Classifier(isValueType: false, beforeFieldInit: true);
        var entry = Access(0, CilOperation.LoadStaticFieldAddress, Field);
        var read = Access(2, CilOperation.LoadStaticField, Field);
        var other = Access(3, CilOperation.StoreStaticField, OtherField);
        var accessor = Method with { IsStatic = true };
        ImmutableArray<CilInstruction> body = [entry, new(1, 2, CilOperation.Pop, new CilOperand.None()), read, other];

        Assert.True(classifier.IsInitializedFor(accessor, null, body, null, read));
        Assert.False(classifier.IsInitializedFor(accessor, null, body, null, entry));
        Assert.False(classifier.IsInitializedFor(accessor, null, body, null, other));
        // A field address the body keeps is an ordinary access, not an entry check.
        Assert.False(classifier.IsInitializedFor(accessor, null, [entry, read], null, read));
    }

    // Of two entry accesses to one type (the entry check a BeforeFieldInit type's
    // first access moves to, then that access folded to the same check), only the
    // second finds the type initialized: the first runs before anything checked it.
    [Fact]
    public void TheFirstOfTwoEntryAccessesToOneTypeKeepsItsCheck()
    {
        var classifier = Classifier(isValueType: false, beforeFieldInit: true);
        var first = Access(0, CilOperation.LoadStaticFieldAddress, Field);
        var second = Access(2, CilOperation.LoadStaticFieldAddress, Field);
        var read = Access(4, CilOperation.LoadStaticField, Field);
        var accessor = Method with { IsStatic = true };
        ImmutableArray<CilInstruction> body =
        [
            first, new(1, 2, CilOperation.Pop, new CilOperand.None()),
            second, new(3, 4, CilOperation.Pop, new CilOperand.None()),
            read,
        ];

        Assert.False(classifier.IsInitializedFor(accessor, null, body, null, first));
        Assert.True(classifier.IsInitializedFor(accessor, null, body, null, second));
        Assert.True(classifier.IsInitializedFor(accessor, null, body, null, read));
    }

    // A proof of the body names the accesses an earlier access of the same type covers; a proof of another snapshot of
    // the body, or of an instruction that is not its own, proves nothing.
    [Fact]
    public void AnAccessTheBodysProofNamesFindsItsTypeInitialized()
    {
        var classifier = Classifier(isValueType: false, beforeFieldInit: true);
        var first = Access(0, CilOperation.LoadStaticField, Field);
        var second = Access(1, CilOperation.LoadStaticField, Field);
        var accessor = Method with { IsStatic = true };
        ImmutableArray<CilInstruction> body = [first, second];
        var proof = new ArrayBoundsProof(body, [], [], []) { InitializedOffsets = [1] };

        Assert.True(classifier.IsInitializedFor(accessor, null, body, proof, second));
        Assert.False(classifier.IsInitializedFor(accessor, null, body, proof, first));
        Assert.False(classifier.IsInitializedFor(accessor, null, [first, second], proof, second));
        Assert.False(classifier.IsInitializedFor(accessor, null, body, proof, Access(1, CilOperation.LoadStaticField, Field)));
    }

    // The classifier asks the access classifier first: an instruction it does not name a static field access has no
    // type to find initialized, and its owner is never read.
    [Fact]
    public void AnInstructionTheAccessClassifierRejectsIsNotInitialized()
    {
        var read = Access(0, CilOperation.LoadStaticField, Field);
        var classifier = new StaticFieldInitializationClassifier(
            PreciseTypes(), new ScriptedAccesses(false), new UnaskedOwners(), new ScriptedEntries([]));

        Assert.False(classifier.IsInitializedFor(Method, null, [read], null, read));
        Assert.True(Classifier(isValueType: false, beforeFieldInit: false).IsInitializedFor(Method, null, [read], null, read));
    }

    // The entries the entry reader names initialize their types for the rest of the body, whatever the body's shape.
    [Fact]
    public void AnEntryTheEntryReaderNamesInitializesItsType()
    {
        var entry = Access(0, CilOperation.LoadStaticFieldAddress, Field);
        var read = Access(2, CilOperation.LoadStaticField, Field);
        var accessor = Method with { IsStatic = true };
        var classifier = new StaticFieldInitializationClassifier(
            PreciseTypes(), new ScriptedAccesses(true), new StaticFieldOwnerReader(new Fields()), new ScriptedEntries([entry]));

        Assert.True(classifier.IsInitializedFor(accessor, null, [entry, read], null, read));
        Assert.False(Classifier(isValueType: false, beforeFieldInit: false).IsInitializedFor(accessor, null, [entry, read], null, read));
    }

    [Fact]
    public void RejectsMissingDependenciesAndInput()
    {
        var types = new Types(new(Type, "", "Owner", false, [], []));
        var accesses = new StaticFieldAccessClassifier();
        var owners = new StaticFieldOwnerReader(new Fields());
        var entries = new EntryStaticAccessReader(accesses);
        Assert.Equal("types", Assert.Throws<ArgumentNullException>(() => new StaticFieldInitializationClassifier(null!, accesses, owners, entries)).ParamName);
        Assert.Equal("accesses", Assert.Throws<ArgumentNullException>(() => new StaticFieldInitializationClassifier(types, null!, owners, entries)).ParamName);
        Assert.Equal("owners", Assert.Throws<ArgumentNullException>(() => new StaticFieldInitializationClassifier(types, accesses, null!, entries)).ParamName);
        Assert.Equal("entries", Assert.Throws<ArgumentNullException>(() => new StaticFieldInitializationClassifier(types, accesses, owners, null!)).ParamName);
        var classifier = Classifier(isValueType: false, beforeFieldInit: false);
        var access = Access(0, CilOperation.LoadStaticField, Field);
        Assert.Throws<ArgumentNullException>(() => classifier.IsInitializedFor(null!, null, [access], null, access));
        Assert.Throws<ArgumentNullException>(() => classifier.IsInitializedFor(Method, null, [access], null, null!));
    }

    private static CilInstruction Access(
        int offset, CilOperation operation, FieldDefinitionModel field, CliTypeIdentity? declaringType = null) =>
        new(offset, offset + 1, operation, new CilOperand.FieldInstance(new FieldInstanceModel(
            field, declaringType ?? Owner, CliTypeIdentity.Primitive("i4", CliValueKind.I4))));

    private static StaticFieldInitializationClassifier Classifier(bool isValueType, bool beforeFieldInit)
    {
        var accesses = new StaticFieldAccessClassifier();
        return new(new Types(new(Type, "", "Owner", isValueType, [], [])
        {
            IsBeforeFieldInit = beforeFieldInit,
        }), accesses, new StaticFieldOwnerReader(new Fields()), new EntryStaticAccessReader(accesses));
    }

    private static Types PreciseTypes() => new(new(Type, "", "Owner", false, [], []));

    private sealed class ScriptedAccesses(bool answer) : IStaticFieldAccessClassifier
    {
        public bool Classify(CilInstruction instruction) => answer;
    }

    private sealed class UnaskedOwners : IStaticFieldOwnerReader
    {
        public StaticFieldOwner Read(CilInstruction access) => throw new InvalidOperationException("The owner was read.");
    }

    private sealed class ScriptedEntries(ImmutableArray<CilInstruction> entries) : IEntryStaticAccessReader
    {
        public ImmutableArray<CilInstruction> Read(ImmutableArray<CilInstruction> body) => entries;
    }

    private sealed class Types(TypeDefinitionModel definition) : ITypeRepository
    {
        public TypeDefinitionModel GetTypeDefinition(EntityKey key)
        {
            Assert.Equal(Type, key);
            return definition;
        }
    }

    private sealed class Fields : IFieldRepository
    {
        public FieldDefinitionModel GetField(EntityKey key) =>
            key == Field.Key ? Field : key == OtherField.Key ? OtherField : throw new KeyNotFoundException();
    }
}
