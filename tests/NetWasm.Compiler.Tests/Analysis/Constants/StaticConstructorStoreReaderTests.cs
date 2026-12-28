// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

// A static constructor's leading constant stores into its own type's statics are what it stores, less a field it
// stores or addresses again; a field only ever stored zero is zero wherever read; and the constructor is complete when
// those stores and a return are all it does, with no handler.
public sealed class StaticConstructorStoreReaderTests
{
    private static readonly AssemblyIdentity Fixture = new("StaticConstructorStores");
    private static readonly EntityKey OwnerKey = new(Fixture, 0x02000001);
    private static readonly EntityKey OtherKey = new(Fixture, 0x02000002);
    private static readonly MethodDefinitionModel Initializer =
        new(new(Fixture, 0x06000001), OwnerKey, ".cctor", true, MethodSignatureModel.Create(CliValueKind.Void), 1);
    private static readonly EntityKey A = new(Fixture, 0x04000001);
    private static readonly EntityKey B = new(Fixture, 0x04000002);
    private static readonly EntityKey C = new(Fixture, 0x04000003);
    private static readonly EntityKey Foreign = new(Fixture, 0x04000004);

    [Fact]
    public void ATypeWithoutAStaticConstructorStoresNothingAndIsComplete()
    {
        var stores = Reader(null, withInitializer: false).Read(Owner(withInitializer: false));

        Assert.Empty(stores.Constants);
        Assert.Empty(stores.ZeroFields);
        Assert.True(stores.Complete);
    }

    [Fact]
    public void AnUndecodableStaticConstructorStoresNothingAndIsNotComplete()
    {
        var stores = Reader(null).Read(Owner());

        Assert.Empty(stores.Constants);
        Assert.Empty(stores.ZeroFields);
        Assert.False(stores.Complete);
    }

    [Fact]
    public void EachLeadingConstantIsReadAsTheStackHoldsIt()
    {
        var stores = Read(
            I(CilOperation.LoadInt32, new CilOperand.ConstantI4(-7)), Store(A),
            I(CilOperation.LoadInt64, new CilOperand.ConstantI8(1L << 40)), Store(B),
            I(CilOperation.LoadNull), Store(C),
            I(CilOperation.Return));

        Assert.Equal(new StoredConstant(CliValueKind.I4, -7, 0), stores.Constants[A]);
        Assert.Equal(new StoredConstant(CliValueKind.I8, 1L << 40, 0), stores.Constants[B]);
        Assert.Equal(new StoredConstant(CliValueKind.ManagedReference, 0, 0), stores.Constants[C]);
        Assert.True(stores.Complete);
    }

    // A literal is one object laid out before the program runs, so storing it runs nothing.
    [Fact]
    public void AStringLiteralIsAConstant()
    {
        var stores = Read(I(CilOperation.LoadString, new CilOperand.UserString("Hello")), Store(A), I(CilOperation.Return));

        Assert.Equal(new StoredConstant(CliValueKind.ManagedReference, 0, 0, "Hello"), stores.Constants[A]);
        Assert.True(stores.Complete);
        Assert.Empty(stores.ZeroFields);
    }

    [Fact]
    public void FloatsOfEitherWidthAreReadAsF()
    {
        var stores = Read(
            I(CilOperation.LoadFloat32, new CilOperand.ConstantF4(1.5f)), Store(A),
            I(CilOperation.LoadFloat64, new CilOperand.ConstantF8(-2.25)), Store(B),
            I(CilOperation.Return));

        Assert.Equal(new StoredConstant(CliValueKind.F8, 0, 1.5), stores.Constants[A]);
        Assert.Equal(new StoredConstant(CliValueKind.F8, 0, -2.25), stores.Constants[B]);
    }

    // Roslyn writes a small long as an int and a widening: signed keeps the sign, unsigned zero-extends.
    [Fact]
    public void AWidenedIntIsALong()
    {
        var stores = Read(
            I(CilOperation.LoadInt32, new CilOperand.ConstantI4(-1)), I(CilOperation.ConvertInt64), Store(A),
            I(CilOperation.LoadInt32, new CilOperand.ConstantI4(-1)), I(CilOperation.ConvertInt64Unsigned), Store(B),
            I(CilOperation.Return));

        Assert.Equal(new StoredConstant(CliValueKind.I8, -1, 0), stores.Constants[A]);
        Assert.Equal(new StoredConstant(CliValueKind.I8, uint.MaxValue, 0), stores.Constants[B]);
        Assert.True(stores.Complete);
    }

    // Only an int widens: a widening of a long, or of nothing, runs as other code would.
    [Theory]
    [InlineData(CilOperation.ConvertInt64)]
    [InlineData(CilOperation.ConvertInt64Unsigned)]
    public void AWideningOfALongEndsTheLeadingStores(CilOperation widening)
    {
        var stores = Read(
            I(CilOperation.LoadInt32, new CilOperand.ConstantI4(3)), Store(A),
            I(CilOperation.LoadInt64, new CilOperand.ConstantI8(4)), I(widening), Store(B),
            I(CilOperation.Return));

        Assert.Equal([A], stores.Constants.Keys);
        Assert.False(stores.Complete);
    }

    // A second constant before the first is stored belongs to what follows, and so does the first.
    [Fact]
    public void AConstantWaitingForItsStoreBelongsToWhatFollows()
    {
        var stores = Read(
            I(CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), Store(A),
            I(CilOperation.LoadInt32, new CilOperand.ConstantI4(2)),
            I(CilOperation.LoadInt32, new CilOperand.ConstantI4(3)), I(CilOperation.Add), Store(B),
            I(CilOperation.Return));

        Assert.Equal([A], stores.Constants.Keys);
        Assert.False(stores.Complete);
    }

    [Theory]
    [InlineData(CilOperation.LoadInt32)]
    [InlineData(CilOperation.LoadInt64)]
    [InlineData(CilOperation.LoadFloat32)]
    [InlineData(CilOperation.LoadFloat64)]
    [InlineData(CilOperation.LoadNull)]
    [InlineData(CilOperation.LoadString)]
    public void EveryConstantKindWaitsForItsStore(CilOperation second)
    {
        CilOperand operand = second switch
        {
            CilOperation.LoadInt32 => new CilOperand.ConstantI4(2),
            CilOperation.LoadInt64 => new CilOperand.ConstantI8(2),
            CilOperation.LoadFloat32 => new CilOperand.ConstantF4(2),
            CilOperation.LoadFloat64 => new CilOperand.ConstantF8(2),
            CilOperation.LoadString => new CilOperand.UserString("two"),
            _ => new CilOperand.None(),
        };
        var stores = Read(
            I(CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), I(second, operand), I(CilOperation.Pop), Store(A),
            I(CilOperation.Return));

        Assert.Empty(stores.Constants);
        Assert.False(stores.Complete);
    }

    // A store into a static the constructor does not initialize runs that type's initializer first: it ends the leading stores.
    [Fact]
    public void AStoreIntoAnotherTypesStaticEndsTheLeadingStores()
    {
        var stores = Read(
            I(CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), Store(A),
            I(CilOperation.LoadInt32, new CilOperand.ConstantI4(2)), Store(Foreign),
            I(CilOperation.LoadInt32, new CilOperand.ConstantI4(3)), Store(B),
            I(CilOperation.Return));

        Assert.Equal([A], stores.Constants.Keys);
        Assert.False(stores.Complete);
    }

    [Theory]
    [InlineData(CilOperation.StoreStaticField)]
    [InlineData(CilOperation.LoadStaticFieldAddress)]
    public void AFieldStoredOrAddressedAgainLaterIsNoConstant(CilOperation again)
    {
        var stores = Read(
            I(CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), Store(A),
            I(CilOperation.LoadInt32, new CilOperand.ConstantI4(2)), Store(B),
            I(CilOperation.Call, new CilOperand.Entity(new(Fixture, 0x06000009))),
            I(CilOperation.LoadInt32, new CilOperand.ConstantI4(5)),
            I(again, new CilOperand.Entity(A)),
            I(CilOperation.Return));

        Assert.Equal([B], stores.Constants.Keys);
        Assert.False(stores.Complete);
    }

    [Fact]
    public void AHandlerMakesTheConstructorIncomplete()
    {
        var stores = Reader(Body([I(CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), Store(A),
            I(CilOperation.Return)]) with
        {
            ExceptionRegions = [new(CilExceptionRegionKind.Finally, 0, 2, 2, 1, null, null)],
        }).Read(Owner());

        Assert.Equal([A], stores.Constants.Keys);
        Assert.False(stores.Complete);
    }

    [Fact]
    public void AConstructorThatEndsOtherThanByReturningIsIncomplete()
    {
        var stores = Read(I(CilOperation.LoadNull), I(CilOperation.Throw));

        Assert.False(stores.Complete);
    }

    [Fact]
    public void AConstructorOfNopsAloneIsIncomplete()
    {
        var stores = Read(I(CilOperation.Nop));

        Assert.Empty(stores.Constants);
        Assert.False(stores.Complete);
    }

    [Fact]
    public void NopsBetweenTheStoresAreSkipped()
    {
        var stores = Read(
            I(CilOperation.Nop), I(CilOperation.LoadInt32, new CilOperand.ConstantI4(9)), I(CilOperation.Nop), Store(A),
            I(CilOperation.Nop), I(CilOperation.Return));

        Assert.Equal(new StoredConstant(CliValueKind.I4, 9, 0), stores.Constants[A]);
        Assert.True(stores.Complete);
    }

    // Zero is a field's start, so a field every store of which stores zero holds zero wherever it is read.
    [Theory]
    [InlineData(CilOperation.LoadInt32)]
    [InlineData(CilOperation.LoadInt64)]
    [InlineData(CilOperation.LoadFloat32)]
    [InlineData(CilOperation.LoadFloat64)]
    [InlineData(CilOperation.LoadNull)]
    public void AFieldOnlyEverStoredZeroIsAZeroField(CilOperation zero)
    {
        CilOperand operand = zero switch
        {
            CilOperation.LoadInt32 => new CilOperand.ConstantI4(0),
            CilOperation.LoadInt64 => new CilOperand.ConstantI8(0),
            CilOperation.LoadFloat32 => new CilOperand.ConstantF4(0),
            CilOperation.LoadFloat64 => new CilOperand.ConstantF8(0),
            _ => new CilOperand.None(),
        };
        var stores = Read(
            I(CilOperation.Call, new CilOperand.Entity(new(Fixture, 0x06000009))),
            I(zero, operand), Store(A),
            I(CilOperation.Return));

        Assert.Equal([A], stores.ZeroFields);
    }

    // -0.0 is not the zero a field starts as, nor is any other value.
    [Theory]
    [InlineData(CilOperation.LoadInt32)]
    [InlineData(CilOperation.LoadInt64)]
    [InlineData(CilOperation.LoadFloat32)]
    [InlineData(CilOperation.LoadFloat64)]
    [InlineData(CilOperation.LoadString)]
    public void ANonZeroOrNegativeZeroStoreIsNoZeroField(CilOperation value)
    {
        CilOperand operand = value switch
        {
            CilOperation.LoadInt32 => new CilOperand.ConstantI4(1),
            CilOperation.LoadInt64 => new CilOperand.ConstantI8(1),
            CilOperation.LoadFloat32 => new CilOperand.ConstantF4(-0.0f),
            CilOperation.LoadString => new CilOperand.UserString(""),
            _ => new CilOperand.ConstantF8(-0.0),
        };
        var stores = Read(I(value, operand), Store(A), I(CilOperation.Return));

        Assert.Empty(stores.ZeroFields);
    }

    // `a = b = value`, and a widened int: every store takes the constant before it.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void AChainedAssignmentStoresItsValueInEachField(int value)
    {
        var stores = Read(I(CilOperation.LoadInt32, new CilOperand.ConstantI4(value)), I(CilOperation.Duplicate), Store(A),
            I(CilOperation.ConvertInt64), Store(B), I(CilOperation.Return));

        Assert.True(stores.ZeroFields.SetEquals(value == 0 ? [A, B] : []));
    }

    // A call that takes nothing and is false on NetWasm stores zero; another call does not.
    [Theory]
    [InlineData("System.OperatingSystem", "IsLinux", 0, true)]
    [InlineData("System.OperatingSystem", "IsBrowser", 0, false)]
    [InlineData("System.OperatingSystem", "IsLinux", 1, false)]
    public void ANeverTruePlatformCheckStoresZero(string type, string name, int parameters, bool zero)
    {
        var declaring = CliTypeIdentity.Named(Fixture, type[..type.LastIndexOf('.')], type[(type.LastIndexOf('.') + 1)..], false);
        var definition = new MethodDefinitionModel(new(Fixture, 0x06000005), OtherKey, name, true,
            MethodSignatureModel.Create(CliValueKind.I4, [.. Enumerable.Repeat(CliValueKind.I4, parameters)]), 1);
        var check = new MethodInstanceModel(definition, declaring, [], definition.Signature);
        var stores = Read(I(CilOperation.Call, new CilOperand.MethodInstance(check)), Store(A), I(CilOperation.Return));

        Assert.Equal(zero, stores.ZeroFields.Contains(A));
    }

    [Fact]
    public void AnInstanceMethodCallStoresNoZero()
    {
        var definition = new MethodDefinitionModel(new(Fixture, 0x06000005), OtherKey, "IsLinux", false,
            MethodSignatureModel.Create(CliValueKind.I4), 1);
        var check = new MethodInstanceModel(definition,
            CliTypeIdentity.Named(Fixture, "System", "OperatingSystem", false), [], definition.Signature);
        var stores = Read(I(CilOperation.Call, new CilOperand.MethodInstance(check)), Store(A), I(CilOperation.Return));

        Assert.Empty(stores.ZeroFields);
    }

    // A value from another path could arrive where a branch or a handler enters between the zero and its store.
    [Fact]
    public void ABranchIntoTheStoreKeepsTheFieldFromTheZeroFields()
    {
        var stores = Read(
            I(CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            I(CilOperation.BranchIfTrue, new CilOperand.BranchTarget(4)),
            I(CilOperation.LoadInt32, new CilOperand.ConstantI4(2)),
            I(CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            Store(A),
            I(CilOperation.Return));

        Assert.Empty(stores.ZeroFields);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AHandlerEnteringAtTheStoreKeepsTheFieldFromTheZeroFields(bool filter)
    {
        var stores = Reader(Body([
            I(CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            Store(A),
            I(CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            Store(B),
            I(CilOperation.Return)]) with
        {
            ExceptionRegions = [filter
                ? new(CilExceptionRegionKind.Filter, 4, 1, 4, 1, null, 1)
                : new(CilExceptionRegionKind.Catch, 4, 1, 1, 1, null, null)],
        }).Read(Owner());

        Assert.Equal([B], stores.ZeroFields);
    }

    // A branch entering after the store is not between the zero and it.
    [Fact]
    public void ABranchPastTheStoreLeavesTheZeroField()
    {
        var stores = Read(
            I(CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            Store(A),
            I(CilOperation.Branch, new CilOperand.BranchTarget(3)),
            I(CilOperation.Return));

        Assert.Equal([A], stores.ZeroFields);
    }

    [Fact]
    public void AnAddressedFieldIsNoZeroFieldEvenWhereEveryStoreStoresZero()
    {
        var stores = Read(
            I(CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), Store(A),
            I(CilOperation.LoadStaticFieldAddress, new CilOperand.Entity(A)), I(CilOperation.Pop),
            I(CilOperation.Return));

        Assert.Empty(stores.ZeroFields);
    }

    // A store at the first instruction has no value before it in the body.
    [Fact]
    public void AStoreWithNothingBeforeItIsNoZeroField()
    {
        var stores = Read(Store(A), I(CilOperation.Return));

        Assert.Empty(stores.ZeroFields);
    }

    [Fact]
    public void EachTypeIsReadOnce()
    {
        var reads = new Bodies(Body([I(CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), Store(A),
            I(CilOperation.Return)]));
        var reader = new StaticConstructorStoreReader(new OwnStatics(), new Facts(withInitializer: true), reads, new BranchTargetFinder(), new StoredValueFinder());

        var first = reader.Read(Owner());
        var second = reader.Read(Owner());

        Assert.Same(first, second);
        Assert.Equal(1, reads.Count);
    }

    [Fact]
    public void ANullOwnerIsRefused() =>
        Assert.Throws<ArgumentNullException>(() => Reader(null).Read(null!));

    private static StaticConstructorStores Read(params CilInstruction[] instructions) =>
        Reader(Body(instructions)).Read(Owner());

    [Fact]
    public void NeedsItsOwnStaticsTheBranchTargetsAndTheStoredValues()
    {
        Assert.Throws<ArgumentNullException>(() => new StaticConstructorStoreReader(null!, new Facts(true), new Bodies(null),
            new BranchTargetFinder(), new StoredValueFinder()));
        Assert.Throws<ArgumentNullException>(() => new StaticConstructorStoreReader(new OwnStatics(), new Facts(true), new Bodies(null), null!,
            new StoredValueFinder()));
        Assert.Throws<ArgumentNullException>(() => new StaticConstructorStoreReader(new OwnStatics(), new Facts(true), new Bodies(null),
            new BranchTargetFinder(), null!));
    }

    private static StaticConstructorStoreReader Reader(CilMethodBody? body, bool withInitializer = true) =>
        new(new OwnStatics(), new Facts(withInitializer), new Bodies(body), new BranchTargetFinder(), new StoredValueFinder());

    private static TypeDefinitionModel Owner(bool withInitializer = true) =>
        new(OwnerKey, "Fixture", "Owner", false, [A, B, C], withInitializer ? [Initializer.Key] : []);

    private static CilMethodBody Body(CilInstruction[] instructions) =>
        new(Initializer, 8, [], [.. instructions.Select((instruction, index) => instruction with
        {
            Offset = index,
            NextOffset = index + 1,
        })]);

    private static CilInstruction Store(EntityKey field) => I(CilOperation.StoreStaticField, new CilOperand.Entity(field));

    private static CilInstruction I(CilOperation operation, CilOperand? operand = null) =>
        new(0, 1, operation, operand ?? new CilOperand.None());

    // Every static but the foreign one belongs to the constructor, whose body is read from its definition.
    private sealed class OwnStatics : IOwnStaticFieldClassifier
    {
        public bool Classify(MethodDefinitionModel constructor, CliTypeIdentity? instantiation, CilInstruction access)
        {
            Assert.Same(Initializer, constructor);
            Assert.Null(instantiation);
            return CilOperands.FieldKey(access.Operand) != Foreign;
        }
    }

    private sealed class Facts(bool withInitializer) : IMethodRepository
    {
        public MethodDefinitionModel GetMethod(EntityKey key) => withInitializer && key == Initializer.Key
            ? Initializer
            : throw new KeyNotFoundException(key.ToString());
    }

    private sealed class Bodies(CilMethodBody? body) : ICalleeMethodBodyReader
    {
        public int Count { get; private set; }

        public bool TryReadMethodBody(MethodDefinitionModel method, [NotNullWhen(true)] out CilMethodBody? read)
        {
            Count++;
            read = body;
            return body is not null;
        }

        public bool TryReadMethodBody(MethodInstanceModel method, [NotNullWhen(true)] out CilMethodBody? read) =>
            throw new InvalidOperationException("A static constructor is read by its definition.");
    }
}
