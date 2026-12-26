// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.AddressLifetimes;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.AddressLifetimes;

using static AddressLifetimesKit;

public sealed class StoredAddressDetectorTests
{
    private static readonly OwnVariablePartReader Variables = new(Fields, Parts, ArgumentTypes);
    private static readonly StoredAddressDetector Detector = new(Carriers, Fields, Called, Given, Variables, Parts);
    private static readonly MethodInstanceModel Of = Method(10, View, [Object]);
    private static readonly MethodInstanceModel OfAddress = Method(11, View, [To(Int32)]);
    private static readonly MethodInstanceModel OfView = Method(12, View, [View]);
    private static readonly MethodInstanceModel OfNative = Method(13, View, [Native]);
    private static readonly MethodInstanceModel CreateDefault = Constructor(14, Int32);
    private static readonly MethodInstanceModel Somewhere = Method(15, To(View), [Native]);
    private static readonly MethodInstanceModel Virtual = Method(16, View, [Int32], Owner);

    public static TheoryData<string> Shapes() => [.. Cases.Keys];

    [Theory]
    [MemberData(nameof(Shapes))]
    public void AnAddressStoredPastTheMethodIsFound(string shape)
    {
        var (method, constructed, write, expected) = Cases[shape];

        Assert.Equal(expected, Detected(Detector, Code(method, code => write(code).Op(CilOperation.Return), constructed)));
    }

    // The values two paths leave are not the last call's alone, so a store starting a block is found.
    [Fact]
    public void AStoreThatStartsABlockIsFound()
    {
        var code = Code(Grow, static code => code.Argument(0).Op(CilOperation.LoadNull).Call(Of).Op(CilOperation.StoreField, Left).Op(CilOperation.Return));

        Assert.False(Detector.Detect(code, 3));
        Assert.True(Detector.Detect(code with { First = 3, Block = code.Block[3..] }, 0));
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new StoredAddressDetector(null!, Fields, Called, Given, Variables, Parts));
        Assert.Throws<ArgumentNullException>(() => new StoredAddressDetector(Carriers, null!, Called, Given, Variables, Parts));
        Assert.Throws<ArgumentNullException>(() => new StoredAddressDetector(Carriers, Fields, null!, Given, Variables, Parts));
        Assert.Throws<ArgumentNullException>(() => new StoredAddressDetector(Carriers, Fields, Called, null!, Variables, Parts));
        Assert.Throws<ArgumentNullException>(() => new StoredAddressDetector(Carriers, Fields, Called, Given, null!, Parts));
        Assert.Throws<ArgumentNullException>(() => new StoredAddressDetector(Carriers, Fields, Called, Given, Variables, null!));
        Assert.Throws<ArgumentNullException>(() => Detector.Detect(null!, 0));
    }

    // A method of the ref struct Pair, a constructor of View, and one with nothing of a caller's to store an address in.
    private static readonly MethodInstanceModel Grow = Method(1, Void, [View, To(Int32), Native], Pair);
    private static readonly MethodInstanceModel Create = Constructor(2, To(Int32));
    private static readonly MethodInstanceModel Nothing = Method(20, Void, []);
    private static readonly MethodInstanceModel Bytes = Method(21, Void, [To(Int32), View]);
    private static readonly MethodInstanceModel Numbers = Method(22, Void, [To(Native), To(Int32)]);
    private static readonly MethodInstanceModel Plain = Method(3, Void, [To(Int32), Native]);
    private static readonly MethodInstanceModel Both = Method(4, Void, [To(Int32), To(View)], View);

    private static readonly Dictionary<string, (MethodInstanceModel Method, bool Constructed, Func<CilBuilder, CilBuilder> Write, string Expected)> Cases = new()
    {
        ["a number"] = (Grow, false, static code => code.Argument(0).Int(1).Op(CilOperation.StoreField, Count), ""),
        ["a ref struct given"] = (Grow, false, static code => code.Argument(0).Argument(1).Op(CilOperation.StoreField, Left), "StoreField"),
        ["the result of a call given an object"] = (Grow, false, static code => code.Argument(0).Op(CilOperation.LoadNull).Call(Of)
            .Op(CilOperation.StoreField, Left), ""),
        ["the result of a virtual call given a number"] = (Grow, false, static code => code.Argument(0).Op(CilOperation.LoadNull).Int(1)
            .Call(Virtual, CilOperation.CallVirtual).Op(CilOperation.StoreField, Left), ""),
        ["a new ref struct given a number"] = (Grow, false, static code => code.Argument(0).Int(1).Call(CreateDefault, CilOperation.NewObject)
            .Op(CilOperation.StoreField, Left), ""),
        ["the result of a call given an address"] = (Grow, false, static code => code.Argument(0).Argument(2).Call(OfAddress)
            .Op(CilOperation.StoreField, Left), "StoreField"),
        ["the result of a call given a ref struct"] = (Grow, false, static code => code.Argument(0).Argument(1).Call(OfView)
            .Op(CilOperation.StoreField, Left), "StoreField"),
        ["the result of a call given a native int"] = (Grow, false, static code => code.Argument(0).Argument(3).Call(OfNative)
            .Op(CilOperation.StoreField, Left), "StoreField"),
        ["a ref struct's field"] = (Grow, false, static code => code.Argument(0).Of(PairLocal).Op(CilOperation.LoadField, Left)
            .Op(CilOperation.StoreField, Left), "StoreField"),
        ["a ref struct copied whole"] = (Grow, false, static code => code.Argument(0).Of(PairLocal).Typed(CilOperation.LoadObject, Pair)
            .Typed(CilOperation.StoreObject, Pair), "StoreObject"),
        ["a ref struct block copied"] = (Grow, false, static code => code.Argument(0).Of(PairLocal).Typed(CilOperation.CopyObject, Pair), "CopyObject"),
        ["a plain struct block copied"] = (Grow, false, static code => code.Argument(2).Argument(2).Typed(CilOperation.CopyObject, Int32), ""),
        ["an address into a new object's own field"] = (Create, true, static code => code.Argument(0).Argument(1).Op(CilOperation.StoreField, First), ""),
        ["an address into a field of the caller's"] = (Create, false, static code => code.Argument(0).Argument(1).Op(CilOperation.StoreField, First),
            "StoreField"),
        ["an address into a new object's own field, with a caller's ref struct at hand"] = (Both, true, static code => code.Argument(0).Argument(1)
            .Op(CilOperation.StoreField, First), ""),
        ["a ref struct before a call that returns nothing"] = (Grow, false, static code => code.Argument(0).Argument(1).Call(Nothing)
            .Op(CilOperation.StoreField, Left), "StoreField"),
        ["a ref struct through the address of a number"] = (Bytes, false, static code => code.Argument(0).Argument(1)
            .Typed(CilOperation.StoreObject, View), "StoreObject"),
        ["an address as a number"] = (Numbers, false, static code => code.Argument(0).Argument(1)
            .Typed(CilOperation.StoreObject, Native), "StoreObject"),
        ["a ref struct into a local, whole"] = (Plain, false, static code => code.Of(ViewLocal).Of(ViewLocal).Typed(CilOperation.LoadObject, View)
            .Typed(CilOperation.StoreObject, View), ""),
        ["an address into a local of another type"] = (Plain, false, static code => code.Of(PairLocal).Argument(0).Op(CilOperation.StoreField, First), "StoreField"),
        ["an address through a reference made of a pointer"] = (Plain, false, static code => code.Argument(1).Set(AddressLocal).Get(AddressLocal)
            .Argument(0).Op(CilOperation.StoreField, First), "StoreField"),
        ["a local's field"] = (Plain, false, static code => code.Of(ViewLocal).Argument(0).Op(CilOperation.StoreField, First), ""),
        ["through a pointer"] = (Plain, false, static code => code.Argument(1).Get(ViewLocal).Typed(CilOperation.StoreObject, View), "StoreObject"),
        ["through an address a call found"] = (Plain, false, static code => code.Argument(1).Call(Somewhere).Get(ViewLocal)
            .Typed(CilOperation.StoreObject, View), "StoreObject"),
    };
}
