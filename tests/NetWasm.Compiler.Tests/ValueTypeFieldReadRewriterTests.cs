// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

using static ValueTypeFieldBodies;

// The load of a value type's local or argument just before a read of its field is the load of its address instead, where
// control can only fall into the field read and the value is a local or an argument of a value type.
public sealed class ValueTypeFieldReadRewriterTests
{
    [Fact]
    public void ALoadBeforeAnAdjacentFieldReadBecomesTheSelectedAddressLoad()
    {
        var body = Body(Method(isStatic: true), [Value], Load(0, CilOperation.LoadLocal, 0), FieldLoad(1));
        var addressLoads = new AddressLoads(new() { [0] = CilOperation.LoadLocalAddress });

        var rewritten = Rewrite(body, new Entries([]), addressLoads);

        Assert.Equal(CilOperation.LoadLocalAddress, rewritten.Instructions[0].Operation);
        Assert.Equal(new CilOperand.Index(0), rewritten.Instructions[0].Operand);
        Assert.Equal(CilOperation.LoadField, rewritten.Instructions[1].Operation);
        Assert.Equal([0], addressLoads.Asked);
    }

    [Fact]
    public void EveryAdjacentPairIsRewritten()
    {
        var body = Body(Method(isStatic: true), [Value],
            Load(0, CilOperation.LoadLocal, 0), FieldLoad(1), Load(2, CilOperation.LoadArgument, 0), FieldLoad(3));
        var addressLoads = new AddressLoads(new() { [0] = CilOperation.LoadLocalAddress, [2] = CilOperation.LoadArgumentAddress });

        var rewritten = Rewrite(body, new Entries([]), addressLoads);

        Assert.Equal([CilOperation.LoadLocalAddress, CilOperation.LoadField, CilOperation.LoadArgumentAddress, CilOperation.LoadField],
            rewritten.Instructions.Select(static instruction => instruction.Operation));
    }

    // The selector is asked only after the cheaper checks pass: the field read, its adjacency and its entries.
    [Fact]
    public void ALoadThatIsNotFollowedByAFieldReadAsksNoSelector()
    {
        var body = Body(Method(isStatic: true), [Value], Load(0, CilOperation.LoadLocal, 0),
            new CilInstruction(1, 2, CilOperation.Pop, new CilOperand.None()));
        var addressLoads = new AddressLoads([]);

        Assert.Same(body, Rewrite(body, new Entries([]), addressLoads));
        Assert.Empty(addressLoads.Asked);
    }

    [Fact]
    public void ALoadThatDoesNotEndWhereTheFieldReadStartsAsksNoSelector()
    {
        var body = Body(Method(isStatic: true), [Value], Load(0, CilOperation.LoadLocal, 0) with { NextOffset = 5 }, FieldLoad(1));
        var addressLoads = new AddressLoads([]);

        Assert.Same(body, Rewrite(body, new Entries([]), addressLoads));
        Assert.Empty(addressLoads.Asked);
    }

    [Fact]
    public void AFieldReadControlCanEnterOtherwiseThanByFallingThroughIsLeftAlone()
    {
        var body = Body(Method(isStatic: true), [Value], Load(0, CilOperation.LoadLocal, 0), FieldLoad(1));
        var addressLoads = new AddressLoads(new() { [0] = CilOperation.LoadLocalAddress });

        Assert.Same(body, Rewrite(body, new Entries([1]), addressLoads));
        Assert.Empty(addressLoads.Asked);
    }

    [Fact]
    public void ALoadTheSelectorGivesNoAddressLoadForIsLeftAlone()
    {
        var body = Body(Method(isStatic: true), [Value], Load(0, CilOperation.LoadLocal, 0), FieldLoad(1));
        var addressLoads = new AddressLoads([]);

        Assert.Same(body, Rewrite(body, new Entries([]), addressLoads));
        Assert.Equal([0], addressLoads.Asked);
    }

    [Fact]
    public void AShortBodyIsReturnedUnchangedWithoutAskingForEntries()
    {
        var body = Body(Method(isStatic: true), [Value], Load(0, CilOperation.LoadLocal, 0));
        var entries = new Entries([]);

        Assert.Same(body, Rewrite(body, entries, new AddressLoads([])));
        Assert.Equal(0, entries.Asked);
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new ValueTypeFieldReadRewriter(null!, new AddressLoads([])));
        Assert.Throws<ArgumentNullException>(() => new ValueTypeFieldReadRewriter(new Entries([]), null!));
        Assert.Throws<ArgumentNullException>(() =>
            ((IMethodRewriteRule)new ValueTypeFieldReadRewriter(new Entries([]), new AddressLoads([]))).Rewrite(null!));
    }

    // With the real entry finder and address load selector: the rewriter as the compiler composes it.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RewriteUsesAddressForAdjacentValueLocalFieldRead(bool generic)
    {
        var valueType = generic ? GenericValue : Value;
        var body = Body(
            Method(isStatic: true),
            [valueType],
            Load(0, CilOperation.LoadLocal, 0),
            FieldLoad(1, valueType));

        var rewritten = Rewrite(body);

        Assert.Equal(CilOperation.LoadLocalAddress, rewritten.Instructions[0].Operation);
        Assert.Equal(new CilOperand.Index(0), rewritten.Instructions[0].Operand);
        Assert.Equal(CilOperation.LoadField, rewritten.Instructions[1].Operation);
    }

    [Fact]
    public void RewriteLeavesFieldReadAtBranchTargetAlone()
    {
        var body = Body(
            Method(isStatic: true),
            [Value],
            Load(0, CilOperation.LoadLocal, 0),
            FieldLoad(1),
            new CilInstruction(
                2,
                3,
                CilOperation.Branch,
                new CilOperand.BranchTarget(1)));

        var rewritten = Rewrite(body);

        Assert.Equal(CilOperation.LoadLocal, rewritten.Instructions[0].Operation);
    }

    [Theory]
    [InlineData(10)]
    [InlineData(20)]
    [InlineData(30)]
    [InlineData(40)]
    public void RewriteLeavesFieldReadAtExceptionBoundaryAlone(int fieldOffset)
    {
        var body = Body(
            Method(isStatic: true),
            [Value],
            Load(fieldOffset - 1, CilOperation.LoadLocal, 0),
            FieldLoad(fieldOffset)) with
        {
            ExceptionRegions =
            [
                new CilExceptionRegion(
                    CilExceptionRegionKind.Filter,
                    10,
                    10,
                    30,
                    10,
                    null,
                    20),
            ],
        };

        var rewritten = Rewrite(body);

        Assert.Equal(CilOperation.LoadLocal, rewritten.Instructions[0].Operation);
    }

    [Theory]
    [InlineData(CilOperation.Nop)]
    [InlineData(CilOperation.Duplicate)]
    [InlineData(CilOperation.Call)]
    [InlineData(CilOperation.Volatile)]
    public void RewriteDoesNotCrossInterveningInstruction(CilOperation operation)
    {
        var body = Body(
            Method(isStatic: true),
            [Value],
            Load(0, CilOperation.LoadLocal, 0),
            new CilInstruction(1, 2, operation, new CilOperand.None()),
            FieldLoad(2));

        var rewritten = Rewrite(body);

        Assert.Equal(CilOperation.LoadLocal, rewritten.Instructions[0].Operation);
    }

    [Theory]
    [InlineData(CliValueKind.I4)]
    [InlineData(CliValueKind.ManagedReference)]
    [InlineData(CliValueKind.ValueType)]
    public void RewritePreservesFinalFieldLoadForEveryFieldStorage(
        CliValueKind fieldKind)
    {
        var fieldType = fieldKind == CliValueKind.ValueType
            ? GenericValue
            : CliTypeIdentity.FromStackKind(fieldKind);
        var body = Body(
            Method(isStatic: true),
            [Value],
            Load(0, CilOperation.LoadLocal, 0),
            FieldLoad(1, Value, fieldType));

        var rewritten = Rewrite(body);

        Assert.Equal(CilOperation.LoadLocalAddress, rewritten.Instructions[0].Operation);
        Assert.Equal(CilOperation.LoadField, rewritten.Instructions[1].Operation);
        var field = Assert.IsType<CilOperand.FieldInstance>(
            rewritten.Instructions[1].Operand);
        Assert.Equal(fieldType, field.Value.FieldType);
    }

    private static CilMethodBody Rewrite(CilMethodBody body) =>
        ((IMethodRewriteRule)new ValueTypeFieldReadRewriter(new NonFallthroughEntryFinder(), new ValueTypeAddressLoadSelector())).Rewrite(body);

    private static CilMethodBody Rewrite(CilMethodBody body, INonFallthroughEntryFinder entries, IValueTypeAddressLoadSelector addressLoads) =>
        new ValueTypeFieldReadRewriter(entries, addressLoads).Rewrite(body);

    // Lists the given offsets as entries and counts how often it is asked.
    private sealed class Entries(int[] offsets) : INonFallthroughEntryFinder
    {
        public int Asked { get; private set; }

        public IReadOnlySet<int> Find(CilMethodBody body)
        {
            Asked++;
            return offsets.ToHashSet();
        }
    }

    // Gives the load at an instruction's offset its address load, and notes the offset of each instruction it is asked about.
    private sealed class AddressLoads(Dictionary<int, CilOperation> byOffset) : IValueTypeAddressLoadSelector
    {
        public List<int> Asked { get; } = [];

        public CilOperation? Select(CilMethodBody body, CilInstruction instruction)
        {
            Asked.Add(instruction.Offset);
            return byOffset.TryGetValue(instruction.Offset, out var operation) ? operation : null;
        }
    }
}
