// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

using static ObjectReplacementFixtures;

public sealed class ObjectUseReaderTests
{
    private static readonly IReadOnlySet<int> Locals = new HashSet<int> { 0, 1 };
    private readonly Addresses _addresses = new();
    private readonly ObjectUseReader _reader;

    public ObjectUseReaderTests() => _reader = new(new StackValueConsumerFinder(new StackValueTakerFinder(new StackEffectResolver(new OperandMethodResolver()))),
        new InstanceFieldReader(), _addresses);

    private ObjectUse? Read(CilBuilder code, int load = 0, params (int Offset, CliValueKind[] Stack)[] stacks) =>
        _reader.Read(Facts(Body(code), stacks), Locals, load);

    [Fact]
    public void AFieldReadAndADropAreUses()
    {
        Assert.Equal(new ObjectUse(0, 1, ObjectUseKind.Read, FirstKey),
            Read(new CilBuilder().Load(0).Access(CilOperation.LoadField, First).Op(CilOperation.Pop).Return()));
        Assert.Equal(new ObjectUse(0, 1, ObjectUseKind.Drop, null), Read(new CilBuilder().Load(0).Op(CilOperation.Pop).Return()));
    }

    // The use lasts until something takes the address.
    [Fact]
    public void AFieldsAddressIsAUseWhereNothingKeepsIt()
    {
        CilBuilder Code() => new CilBuilder().Load(0).Access(CilOperation.LoadFieldAddress, First).Op(CilOperation.LoadInt32, 1)
            .Op(CilOperation.StoreObject, new CilOperand.TypeIdentity(Int32)).Return();
        _addresses.End = 3;

        Assert.Equal(new ObjectUse(0, 1, ObjectUseKind.Address, FirstKey) { End = 3 }, Read(Code()));
        Assert.Equal((1, Int32), _addresses.Asked);

        _addresses.End = null;
        Assert.Null(Read(Code()));
    }

    [Theory]
    [InlineData(CilOperation.BranchIfTrue)]
    [InlineData(CilOperation.BranchIfFalse)]
    public void ANullTestIsAUse(CilOperation branch) =>
        Assert.Equal(new ObjectUse(0, 1, ObjectUseKind.Test, null),
            Read(new CilBuilder().Load(0).Branch(branch, "end").Label("end").Return()));

    [Fact]
    public void ACopyIsAUseOnlyIntoALocalThatHoldsTheObjects()
    {
        Assert.Equal(new ObjectUse(0, 1, ObjectUseKind.Copy, null), Read(new CilBuilder().Copy(0, 1).Return()));
        Assert.Null(Read(new CilBuilder().Copy(0, 2).Return()));
        // Not right after the load.
        Assert.Null(Read(new CilBuilder().Load(0).Op(CilOperation.Nop).Local(CilOperation.StoreLocal, 1).Return()));
    }

    // The object written to is used; one stored into a field of another escapes.
    [Fact]
    public void AFieldWriteIsAUseOfTheObjectItWritesTo()
    {
        var code = new CilBuilder().Load(0).Load(1).Access(CilOperation.StoreField, First).Return();
        (int, CliValueKind[])[] stacks = [(1, [CliValueKind.ManagedReference]), (2, [CliValueKind.ManagedReference, CliValueKind.ManagedReference])];

        Assert.Equal(new ObjectUse(0, 2, ObjectUseKind.Write, FirstKey), Read(code, 0, stacks));
        Assert.Null(_reader.Read(Facts(Body(new CilBuilder().Load(0).Load(1).Access(CilOperation.StoreField, First).Return()), stacks), Locals, 1));
    }

    [Fact]
    public void AWriteThatIsNeverReachedIsNoUse()
    {
        var method = Facts(Body(new CilBuilder().Load(0).Load(1).Access(CilOperation.StoreField, First).Return()));

        Assert.Null(_reader.Read(method with { EntryStacks = ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty }, Locals, 0));
    }

    [Theory]
    [InlineData(CilOperation.Volatile)]
    [InlineData(CilOperation.Unaligned)]
    public void APrefixedAccessKeepsTheObject(CilOperation prefix) =>
        Assert.Null(Read(new CilBuilder().Load(0).Op(prefix).Access(CilOperation.LoadField, First).Op(CilOperation.Pop).Return()));

    [Fact]
    public void AnObjectReturnedOrReadAcrossABlockEscapes()
    {
        Assert.Null(Read(new CilBuilder().Load(0).Op(CilOperation.LoadNull).Op(CilOperation.CompareEqual).Op(CilOperation.Pop).Return()));
        Assert.Null(Read(new CilBuilder().Load(0).Branch(CilOperation.Branch, "next").Label("next").Op(CilOperation.Pop).Return()));
    }

    [Fact]
    public void MissingInputsAreRefused()
    {
        Assert.Throws<ArgumentNullException>(() => _reader.Read(null!, Locals, 0));
        Assert.Throws<ArgumentNullException>(() => _reader.Read(Facts(Body(new CilBuilder().Return())), null!, 0));
    }

    private sealed class Addresses : IFieldAddressUseReader
    {
        public int? End { get; set; }

        public (int Address, CliTypeIdentity Type) Asked { get; private set; }

        public int? Read(ObjectReplacementMethod method, int address, CliTypeIdentity type)
        {
            Asked = (address, type);
            return End;
        }
    }
}
