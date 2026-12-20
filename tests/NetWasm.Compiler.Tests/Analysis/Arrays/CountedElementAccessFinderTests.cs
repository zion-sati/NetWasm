// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Arrays.ElementRangeFixture;

namespace NetWasm.Compiler.Tests.Analysis.Arrays;

// The finder over in-memory bodies: which element accesses index an array in a local or argument at an int local plus a
// constant, and where each part of them is.
public sealed class CountedElementAccessFinderTests
{
    [Fact]
    public void FindsEachAccessAtTheCounterPlusAConstant()
    {
        var code = new CilBuilder()
            // a[i]
            .Local(CilOperation.LoadArgument, 0).Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadArrayElement, Element)
            .Op(CilOperation.Pop)
            // a[i + 1]
            .Local(CilOperation.LoadArgument, 0).Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, 1).Op(CilOperation.Add)
            .Op(CilOperation.LoadArrayElement, Element).Op(CilOperation.Pop)
            // b[i - 2] = 7
            .Local(CilOperation.LoadLocal, 1).Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, 2).Op(CilOperation.Subtract)
            .Op(CilOperation.LoadInt32, 7).Op(CilOperation.StoreArrayElement, Element)
            // ref a[3 + i]
            .Local(CilOperation.LoadArgument, 0).Op(CilOperation.LoadInt32, 3).Local(CilOperation.LoadLocal, 0).Op(CilOperation.Add)
            .Op(CilOperation.LoadArrayElementAddress, Element).Op(CilOperation.Pop)
            .Return().Build();

        var found = Find(code);

        Assert.Equal(
            [
                new CountedElementAccess(2, 0, 1, 1, 0, 0, IntType),
                new CountedElementAccess(8, 4, 5, 7, 0, 1, IntType),
                new CountedElementAccess(15, 10, 11, 13, 0, -2, IntType),
                new CountedElementAccess(20, 16, 18, 19, 0, 3, IntType),
            ],
            found);
    }

    public static TheoryData<string, ImmutableArray<CilInstruction>> OtherAccesses() => new()
    {
        { "an index the counter times a constant", Read(code => code.Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, 2).Op(CilOperation.Multiply)).Build() },
        { "an argument for an index", Read(code => code.Local(CilOperation.LoadArgument, 1)).Build() },
        { "a checked sum", Read(code => code.Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, 1).Op(CilOperation.AddChecked)).Build() },
        { "a constant less the counter", Read(code => code.Op(CilOperation.LoadInt32, 9).Local(CilOperation.LoadLocal, 0).Op(CilOperation.Subtract)).Build() },
        { "two counters", Read(code => code.Local(CilOperation.LoadLocal, 0).Local(CilOperation.LoadLocal, 2).Op(CilOperation.Add)).Build() },
        { "an offset too large", Read(code => code.Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, CountedElementAccessFinder.MaximumOffset + 1).Op(CilOperation.Add)).Build() },
        { "a long counter", Read(code => code.Local(CilOperation.LoadLocal, 4).Op(CilOperation.ConvertInt32)).Build() },
        { "an index read twice", Read(code => code.Local(CilOperation.LoadLocal, 0).Op(CilOperation.Duplicate).Local(CilOperation.StoreLocal, 2)).Build() },
        { "an array of no declared array type", new CilBuilder().Local(CilOperation.LoadLocal, 3).Op(CilOperation.CastClass, new CilOperand.TypeIdentity(Ints))
            .Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadArrayElement, Element).Op(CilOperation.Pop).Return().Build() },
    };

    [Theory]
    [MemberData(nameof(OtherAccesses))]
    public void LeavesOtherAccessesAlone(string shape, ImmutableArray<CilInstruction> code) =>
        Assert.True(Find(code).IsEmpty, shape);

    // The array's declared type gives the element type; an argument's comes from the instance's signature.
    [Fact]
    public void TakesTheElementTypeFromTheSlotsDeclaredType()
    {
        var longs = CliTypeIdentity.SzArray(LongType);
        var method = Method(0x06000003, "Sum", CliTypeIdentity.FromStackKind(CliValueKind.Void), longs, IntType);
        var code = new CilBuilder().Local(CilOperation.LoadArgument, 0).Local(CilOperation.LoadLocal, 0)
            .Op(CilOperation.LoadArrayElement, new CilOperand.TypeIdentity(LongType)).Op(CilOperation.Pop).Return().Build();

        Assert.Equal(LongType, Assert.Single(Find(code, method)).Element);
        Assert.Empty(Find(code, method, withoutInstance: true));
    }

    // In an instance method argument 0 is the receiver and argument 1 the first parameter: an access of the array
    // that parameter holds is found, with its element type.
    [Fact]
    public void ReadsAnInstanceMethodsParameterPastItsReceiver()
    {
        var instance = Instance(Ints, IntType);
        var code = new CilBuilder().Local(CilOperation.LoadArgument, 1).Local(CilOperation.LoadLocal, 0)
            .Op(CilOperation.LoadArrayElement, Element).Op(CilOperation.Pop).Return().Build();

        Assert.Equal(IntType, Assert.Single(Find(code, instance)).Element);
    }

    // The receiver of an instance method, never an array, is not an access's array.
    [Fact]
    public void TheReceiverIsNoArray()
    {
        var instance = Instance(Ints, IntType);
        var code = new CilBuilder().Local(CilOperation.LoadArgument, 0).Local(CilOperation.LoadLocal, 0)
            .Op(CilOperation.LoadArrayElement, Element).Op(CilOperation.Pop).Return().Build();

        Assert.Empty(Find(code, instance));
    }

    // A local's declared type may wear modifiers; the array under them gives the element type.
    [Fact]
    public void LooksThroughALocalsModifiers()
    {
        var code = new CilBuilder().Local(CilOperation.LoadLocal, 1).Local(CilOperation.LoadLocal, 0)
            .Op(CilOperation.LoadArrayElement, Element).Op(CilOperation.Pop).Return().Build();
        var modified = CliTypeIdentity.Modified(Ints, ElementRangeFixture.Object, isRequired: false);
        var body = Body(code);
        var flow = Validate(body with { LocalSignatureTypes = body.LocalSignatureTypes.SetItem(1, modified) });

        Assert.Equal(IntType, Assert.Single(new CountedElementAccessFinder().Find(flow, new StackValueOriginAnalysis().Analyze(flow))).Element);
    }

    // A body that declares no local's type (one the compiler made) shows no array in a local.
    [Fact]
    public void ALocalOfNoDeclaredTypeHoldsNoArray()
    {
        var code = new CilBuilder().Local(CilOperation.LoadLocal, 1).Local(CilOperation.LoadLocal, 0)
            .Op(CilOperation.LoadArrayElement, Element).Op(CilOperation.Pop).Return().Build();
        var flow = Validate(Body(code) with { LocalSignatureTypes = [] });

        Assert.Empty(new CountedElementAccessFinder().Find(flow, new StackValueOriginAnalysis().Analyze(flow)));
    }

    [Fact]
    public void RejectsMissingInput()
    {
        var flow = Validate(Body(new CilBuilder().Return().Build()));
        Assert.Throws<ArgumentNullException>(() => new CountedElementAccessFinder().Find(null!, new StackValueOriginAnalysis().Analyze(flow)));
        Assert.Throws<ArgumentNullException>(() => new CountedElementAccessFinder().Find(flow, null!));
    }

    // void Owner.Run(...) as an instance method of the fixture's owner class.
    private static MethodInstanceModel Instance(params CliTypeIdentity[] parameters)
    {
        var signature = new MethodSignatureModel(CliTypeIdentity.FromStackKind(CliValueKind.Void), [.. parameters]);
        var owner = CliTypeIdentity.Named(ElementRangeFixture.Assembly, "Test", "Owner", isValueType: false);
        return new(new MethodDefinitionModel(new EntityKey(ElementRangeFixture.Assembly, 0x06000005), new EntityKey(ElementRangeFixture.Assembly, 0x02000001),
            "Run", false, signature, 0), owner, [], signature);
    }

    // a[index]; pop; ret.
    private static CilBuilder Read(Func<CilBuilder, CilBuilder> index) =>
        index(new CilBuilder().Local(CilOperation.LoadArgument, 0)).Op(CilOperation.LoadArrayElement, Element).Op(CilOperation.Pop).Return();

    private static ImmutableArray<CountedElementAccess> Find(
        ImmutableArray<CilInstruction> code, MethodInstanceModel? method = null, bool withoutInstance = false)
    {
        var body = Body(code, method);
        if (withoutInstance) body = body with { MethodInstance = null };
        var flow = Validate(body);
        return new CountedElementAccessFinder().Find(flow, new StackValueOriginAnalysis().Analyze(flow));
    }
}
