// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Methods;

namespace NetWasm.Compiler.Wasm.Tests;

using static EmitterTestSupport;

// A value-type local a method builds and returns lives in the caller's return buffer. The method returns it whole
// (`ldloc V`) or through a view of its bytes as the return type (`ldloca V; call Unsafe.As<A, B>; ldobj B`), as CoreLib's
// Matrix4x4 returns the Impl it builds. Every byte of the buffer is written before it is read and before the return,
// since the buffer starts with whatever the caller's temporary held where the frame started zeroed.
public sealed class ReturnBufferLocalFinderTests
{
    private static readonly AssemblyIdentity Program = new("Program");
    private static readonly CliTypeIdentity Impl = Value("Impl");
    private static readonly CliTypeIdentity Pub = Value("Pub");
    private static readonly CliTypeIdentity Big = Value("Big");
    private static readonly CliTypeIdentity Held = Value("Held");
    private static readonly CliTypeIdentity Holder = Value("Holder");
    private static readonly EntityKey Low = Key(0x04000001);
    private static readonly EntityKey High = Key(0x04000002);
    private static readonly EntityKey HighHalf = Key(0x04000003);
    private static readonly EntityKey RefField = Key(0x04000004);
    private static readonly EntityKey LowHalf = Key(0x04000005);
    private static readonly EntityKey Tail = Key(0x04000006);
    private static readonly EntityKey InnerLow = Key(0x04000007);
    private static readonly EntityKey InnerHigh = Key(0x04000008);
    private static readonly EntityKey Shared = Key(0x0400000a);
    private static readonly EntityKey AsKey = Key(0x06000010);
    private static readonly EntityKey AsRefKey = Key(0x06000011);

    private static readonly CliValueKind[] Empty = [];
    private static readonly CliValueKind[] Address = [CliValueKind.ManagedAddress];
    private static readonly CliValueKind[] AddressAndLong = [CliValueKind.ManagedAddress, CliValueKind.I8];
    private static readonly CliValueKind[] TwoAddresses = [CliValueKind.ManagedAddress, CliValueKind.ManagedAddress];
    private static readonly CliValueKind[] AddressAndInt = [CliValueKind.ManagedAddress, CliValueKind.I4];

    [Fact]
    public void AViewOfALocalEveryStoreWritesLivesInTheBuffer()
    {
        var found = Finder().Find(Method(Stores(High), View()), Roots());

        Assert.Equal(new ReturnBufferLocal(0, 8, 9), found);
    }

    // A forwarded temporary leaves nops between the ldobj and the ret; the load the frame skips is the ldobj.
    [Fact]
    public void AViewFollowedByNopsLivesInTheBuffer()
    {
        var value = new[] { CliValueKind.ValueType };
        var found = Finder().Find(Method([.. Stores(High), .. View(), (I(9, CilOperation.Nop), value), (I(10, CilOperation.Nop), value)], Pub),
            Roots());

        Assert.Equal(new ReturnBufferLocal(0, 8, 11), found);
    }

    [Fact]
    public void AWholeLocalEveryStoreWritesLivesInTheBuffer()
    {
        var found = Finder().Find(Method([.. Stores(High), (I(6, CilOperation.LoadLocal, new CilOperand.Index(0)), Empty)], Impl), Roots());

        Assert.Equal(new ReturnBufferLocal(0, 6, 7), found);
    }

    // initobj writes every byte, so the accesses after it need no field layout; the stores before it can leave bytes
    // unwritten.
    [Fact]
    public void AnInitobjWritesEveryByteWhereverItComes()
    {
        (CilInstruction, CliValueKind[])[] body =
        [
            (I(0, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), Empty), (I(1, CilOperation.LoadInt64), Address),
            (I(2, CilOperation.StoreField, new CilOperand.Entity(HighHalf)), AddressAndLong),
            (I(3, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), Empty), (I(4, CilOperation.InitializeObject), Address),
            (I(5, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), Empty), (I(6, CilOperation.LoadInt64), Address),
            (I(7, CilOperation.StoreField, new CilOperand.Entity(High)), AddressAndLong),
        ];

        Assert.Equal(new ReturnBufferLocal(0, 10, 11), Finder().Find(Method(body, View(8)), Roots()));
    }

    [Fact]
    public void ALocalWithAByteNoStoreWritesIsNotKept()
    {
        Assert.Null(Finder().Find(Method(Stores(HighHalf), View()), Roots()));
    }

    [Fact]
    public void ALocalALoadReadsBeforeItsStoreIsNotKept()
    {
        (CilInstruction, CliValueKind[])[] body =
        [
            (I(0, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), Empty), (I(1, CilOperation.LoadInt64), Address),
            (I(2, CilOperation.StoreField, new CilOperand.Entity(Low)), AddressAndLong),
            (I(3, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), Empty),
            (I(4, CilOperation.LoadField, new CilOperand.Entity(High)), Address), (I(5, CilOperation.Pop), [CliValueKind.I8]),
            (I(6, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), Empty), (I(7, CilOperation.LoadInt64), Address),
            (I(8, CilOperation.StoreField, new CilOperand.Entity(High)), AddressAndLong),
        ];

        Assert.Null(Finder().Find(Method(body, View(9)), Roots()));
    }

    // An overlapping field: a store of bytes 0-3 leaves 4-7 unwritten for a load of 0-7, as an explicit layout's int and
    // long at offset 0 do.
    [Fact]
    public void ALoadWiderThanTheStoreBelowItIsNotKept()
    {
        (CilInstruction, CliValueKind[])[] body =
        [
            (I(0, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), Empty), (I(1, CilOperation.LoadInt32), Address),
            (I(2, CilOperation.StoreField, new CilOperand.Entity(LowHalf)), [CliValueKind.ManagedAddress, CliValueKind.I4]),
            (I(3, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), Empty), (I(4, CilOperation.LoadInt64), Address),
            (I(5, CilOperation.StoreField, new CilOperand.Entity(High)), AddressAndLong),
            (I(6, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), Empty),
            (I(7, CilOperation.LoadField, new CilOperand.Entity(Low)), Address), (I(8, CilOperation.Pop), [CliValueKind.I8]),
        ];

        Assert.Null(Finder().Find(Method(body, View(9)), Roots()));
    }

    // ldloca V; ldloca V; ldfld High; stfld High (V.High = V.High) with High never written: the load runs before the store,
    // though its address was pushed after the store's.
    [Fact]
    public void ALoadRunsBeforeTheStoreItFeeds()
    {
        (CilInstruction, CliValueKind[])[] body =
        [
            (I(0, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), Empty), (I(1, CilOperation.LoadInt64), Address),
            (I(2, CilOperation.StoreField, new CilOperand.Entity(Low)), AddressAndLong),
            (I(3, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), Empty),
            (I(4, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), Address),
            (I(5, CilOperation.LoadField, new CilOperand.Entity(High)), TwoAddresses),
            (I(6, CilOperation.StoreField, new CilOperand.Entity(High)), AddressAndLong),
        ];

        Assert.Null(Finder().Find(Method(body, View(7)), Roots()));
    }

    [Fact]
    public void ALoadOfAWrittenFieldKeepsTheLocal()
    {
        (CilInstruction, CliValueKind[])[] body =
        [
            .. Stores(High),
            (I(6, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), Empty),
            (I(7, CilOperation.LoadField, new CilOperand.Entity(Low)), Address), (I(8, CilOperation.Pop), [CliValueKind.I8]),
        ];

        Assert.Equal(new ReturnBufferLocal(0, 11, 12), Finder().Find(Method(body, View(9)), Roots()));
    }

    // ldloca Holder; ldloca V; stfld Holder.Ref: V's address is the value a ref field keeps, which the rule cannot follow.
    [Fact]
    public void ALocalWhoseAddressARefFieldKeepsIsNotKept()
    {
        (CilInstruction, CliValueKind[])[] body =
        [
            (I(0, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), Empty), (I(1, CilOperation.InitializeObject), Address),
            (I(2, CilOperation.LoadLocalAddress, new CilOperand.Index(1)), Empty),
            (I(3, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), Address),
            (I(4, CilOperation.StoreField, new CilOperand.Entity(RefField)), TwoAddresses),
        ];

        Assert.Null(Finder().Find(Method(body, View(5)), Roots()));
    }

    [Theory]
    [InlineData("views another type")]
    [InlineData("views as another type")]
    [InlineData("reads another type")]
    [InlineData("calls another intrinsic")]
    [InlineData("views a larger type")]
    [InlineData("views a type with references")]
    public void AViewThatIsNotTheReturnedBytesKeepsNoLocal(string view)
    {
        var (local, from, to, read, call) = view switch
        {
            "views another type" => (Impl, Pub, Pub, Pub, AsKey),
            "views as another type" => (Impl, Impl, Impl, Pub, AsKey),
            "reads another type" => (Impl, Impl, Pub, Impl, AsKey),
            "calls another intrinsic" => (Impl, Impl, Pub, Pub, AsRefKey),
            "views a larger type" => (Big, Big, Pub, Pub, AsKey),
            _ => (Held, Held, Pub, Pub, AsKey),
        };
        (CilInstruction, CliValueKind[])[] body =
        [
            (I(0, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), Empty), (I(1, CilOperation.InitializeObject), Address),
        ];

        Assert.Null(Finder(read).Find(Method(body, View(2, from, to, call), local: local), Roots()));
    }

    // ldloca V; initobj; ldloca V; call Fill(&V): the call could keep the address or read V.
    [Fact]
    public void ALocalWhoseAddressACallTakesIsNotKept()
    {
        var definition = new MethodDefinitionModel(Key(0x06000012), TypeKey, "Fill", true,
            new MethodSignatureModel(CliValueKind.Void, [CliValueKind.ManagedAddress]), 1);
        var fill = new MethodInstanceModel(definition, Value("Filler"), [], definition.Signature);
        (CilInstruction, CliValueKind[])[] body =
        [
            (I(0, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), Empty), (I(1, CilOperation.InitializeObject), Address),
            (I(2, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), Empty),
            (I(3, CilOperation.Call, new CilOperand.MethodInstance(fill)), Address),
        ];

        Assert.Null(Finder().Find(Method(body, View(4)), Roots()));
    }

    // ldloca V; call Make(); stfld Low: the call takes nothing, so the store's object is V (the repository names Make).
    [Fact]
    public void ACallBetweenAnAddressAndItsStoreKeepsTheLocal()
    {
        (CilInstruction, CliValueKind[])[] body =
        [
            (I(0, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), Empty), (I(1, CilOperation.InitializeObject), Address),
            (I(2, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), Empty),
            (I(3, CilOperation.Call, new CilOperand.Entity(Key(0x06000013))), Address),
            (I(4, CilOperation.StoreField, new CilOperand.Entity(Low)), [CliValueKind.ManagedAddress, CliValueKind.ValueType]),
        ];

        Assert.Equal(new ReturnBufferLocal(0, 7, 8), Finder().Find(Method(body, View(5)), Roots()));
    }

    // ldloca V; ldc.i8; newobj Wrap(long); stfld Low: the constructor takes the long above the address and pushes its
    // value, so the store's object is V.
    [Fact]
    public void AConstructionBetweenAnAddressAndItsStoreKeepsTheLocal()
    {
        var definition = new MethodDefinitionModel(Key(0x06000014), TypeKey, ".ctor", false,
            new MethodSignatureModel(CliValueKind.Void, [CliValueKind.I8]), 1);
        var construct = new MethodInstanceModel(definition, Value("Wrap"), [], definition.Signature);
        (CilInstruction, CliValueKind[])[] body =
        [
            (I(0, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), Empty), (I(1, CilOperation.InitializeObject), Address),
            (I(2, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), Empty), (I(3, CilOperation.LoadInt64), Address),
            (I(4, CilOperation.NewObject, new CilOperand.MethodInstance(construct)), AddressAndLong),
            (I(5, CilOperation.StoreField, new CilOperand.Entity(Low)), [CliValueKind.ManagedAddress, CliValueKind.ValueType]),
        ];

        Assert.Equal(new ReturnBufferLocal(0, 8, 9), Finder().Find(Method(body, View(6)), Roots()));
    }

    // ldloca V; call Log(); ldc.i8; stfld Low: Log returns nothing, so the store pops the long and V.
    [Fact]
    public void AVoidCallBetweenAnAddressAndItsStoreKeepsTheLocal()
    {
        var definition = new MethodDefinitionModel(Key(0x06000015), TypeKey, "Log", true,
            new MethodSignatureModel(CliValueKind.Void, []), 1);
        var log = new MethodInstanceModel(definition, Value("Logger"), [], definition.Signature);
        (CilInstruction, CliValueKind[])[] body =
        [
            (I(0, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), Empty), (I(1, CilOperation.InitializeObject), Address),
            (I(2, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), Empty),
            (I(3, CilOperation.Call, new CilOperand.MethodInstance(log)), Address), (I(4, CilOperation.LoadInt64), Address),
            (I(5, CilOperation.StoreField, new CilOperand.Entity(Low)), AddressAndLong),
        ];

        Assert.Equal(new ReturnBufferLocal(0, 8, 9), Finder().Find(Method(body, View(6)), Roots()));
    }

    // A generic body names its local and the view's types by its type parameter; the instance (Box<Impl>) closes them.
    [Fact]
    public void AGenericBodysViewIsClosedByItsInstance()
    {
        var parameter = CliTypeIdentity.GenericParameter(method: false, 0);
        (CilInstruction, CliValueKind[])[] body =
        [
            (I(0, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), Empty), (I(1, CilOperation.InitializeObject), Address),
        ];
        var method = Method(body, View(2, from: parameter), local: parameter);
        var definition = method.Header.Method;
        var instance = new MethodInstanceModel(definition, CliTypeIdentity.GenericInstantiation(Value("Box"), [Impl]), [],
            definition.Signature);

        Assert.Equal(new ReturnBufferLocal(0, 4, 5),
            Finder().Find(method with { Header = method.Header with { MethodInstance = instance } }, Roots()));
    }

    // V.Low = x; V.High = default (ldflda High; initobj), as Dictionary's Enumerator clears its current pair: the
    // field's address addresses its bytes, so initobj writes the rest of V.
    [Fact]
    public void AnInitobjThroughAFieldAddressWritesTheField()
    {
        (CilInstruction, CliValueKind[])[] body =
        [
            (I(0, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), Empty), (I(1, CilOperation.LoadInt64), Address),
            (I(2, CilOperation.StoreField, new CilOperand.Entity(Low)), AddressAndLong),
            (I(3, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), Empty),
            (I(4, CilOperation.LoadFieldAddress, new CilOperand.Entity(High)), Address), (I(5, CilOperation.InitializeObject), Address),
        ];

        Assert.Equal(new ReturnBufferLocal(0, 8, 9), Finder().Find(Method(body, View(6)), Roots()));
    }

    // V.High.InnerLow = a; V.High.InnerHigh = b: each store through High's address writes its bytes within High.
    [Fact]
    public void StoresThroughAFieldAddressWriteWithinTheField()
    {
        Assert.Equal(new ReturnBufferLocal(0, 13, 14), Finder().Find(Method([.. NestedStores(InnerLow, InnerHigh)], View(11)), Roots()));
        Assert.Null(Finder().Find(Method([.. NestedStores(InnerLow, InnerLow)], View(11)), Roots()));
    }

    // V.Low = x; V.High = default lowered to `ldflda High; dup; stfld InnerLow; stfld InnerHigh`, as Dictionary's
    // Enumerator clears its current pair: each copy of the field address writes its half.
    [Fact]
    public void EachCopyOfADuplicatedAddressWritesWhereItIsConsumed()
    {
        (CilInstruction, CliValueKind[])[] body =
        [
            (I(0, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), Empty), (I(1, CilOperation.LoadInt64), Address),
            (I(2, CilOperation.StoreField, new CilOperand.Entity(Low)), AddressAndLong),
            (I(3, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), Empty),
            (I(4, CilOperation.LoadFieldAddress, new CilOperand.Entity(High)), Address), (I(5, CilOperation.Duplicate), Address),
            (I(6, CilOperation.LoadInt32), TwoAddresses),
            (I(7, CilOperation.StoreField, new CilOperand.Entity(InnerLow)), [CliValueKind.ManagedAddress, CliValueKind.ManagedAddress, CliValueKind.I4]),
            (I(8, CilOperation.LoadInt32), Address), (I(9, CilOperation.StoreField, new CilOperand.Entity(InnerHigh)), AddressAndInt),
        ];
        (CilInstruction, CliValueKind[])[] whole =
        [
            (I(0, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), Empty), (I(1, CilOperation.Duplicate), Address),
            (I(2, CilOperation.LoadInt64), TwoAddresses),
            (I(3, CilOperation.StoreField, new CilOperand.Entity(Low)), [CliValueKind.ManagedAddress, CliValueKind.ManagedAddress, CliValueKind.I8]),
            (I(4, CilOperation.LoadInt64), Address), (I(5, CilOperation.StoreField, new CilOperand.Entity(HighHalf)), AddressAndLong),
        ];

        Assert.Equal(new ReturnBufferLocal(0, 12, 13), Finder().Find(Method(body, View(10)), Roots()));
        // A dup of V's own address: Low and HighHalf write bytes 0-11, so 12-15 stay unwritten.
        Assert.Null(Finder().Find(Method(whole, View(6)), Roots()));
    }

    // V.High.InnerLow read before any store: the bytes are not written yet.
    [Fact]
    public void ALoadThroughAFieldAddressReadsOnlyWrittenBytes()
    {
        (CilInstruction, CliValueKind[])[] read =
        [
            (I(0, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), Empty),
            (I(1, CilOperation.LoadFieldAddress, new CilOperand.Entity(High)), Address),
            (I(2, CilOperation.LoadField, new CilOperand.Entity(InnerLow)), Address), (I(3, CilOperation.Pop), [CliValueKind.I4]),
            (I(4, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), Empty), (I(5, CilOperation.InitializeObject), Address),
        ];

        (CilInstruction, CliValueKind[])[] written =
        [
            (I(0, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), Empty), (I(1, CilOperation.InitializeObject), Address),
            (I(2, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), Empty),
            (I(3, CilOperation.LoadFieldAddress, new CilOperand.Entity(High)), Address),
            (I(4, CilOperation.LoadField, new CilOperand.Entity(InnerLow)), Address), (I(5, CilOperation.Pop), [CliValueKind.I4]),
        ];

        Assert.Null(Finder().Find(Method(read, View(6)), Roots()));
        Assert.Equal(new ReturnBufferLocal(0, 8, 9), Finder().Find(Method(written, View(6)), Roots()));
    }

    // A field address passed to a call, or naming bytes past its field (High's own offset within High), keeps V.
    [Fact]
    public void AFieldAddressACallTakesOrOverrunsKeepsNoLocal()
    {
        var definition = new MethodDefinitionModel(Key(0x06000016), TypeKey, "Fill", true,
            new MethodSignatureModel(CliValueKind.Void, [CliValueKind.ManagedAddress]), 1);
        var fill = new MethodInstanceModel(definition, Value("Filler"), [], definition.Signature);
        (CilInstruction, CliValueKind[])[] taken =
        [
            (I(0, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), Empty), (I(1, CilOperation.InitializeObject), Address),
            (I(2, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), Empty),
            (I(3, CilOperation.LoadFieldAddress, new CilOperand.Entity(High)), Address),
            (I(4, CilOperation.Call, new CilOperand.MethodInstance(fill)), Address),
        ];
        (CilInstruction, CliValueKind[])[] overrun =
        [
            (I(0, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), Empty), (I(1, CilOperation.InitializeObject), Address),
            (I(2, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), Empty),
            (I(3, CilOperation.LoadFieldAddress, new CilOperand.Entity(High)), Address),
            (I(4, CilOperation.LoadInt64), Address), (I(5, CilOperation.StoreField, new CilOperand.Entity(High)), AddressAndLong),
        ];

        Assert.Null(Finder().Find(Method(taken, View(5)), Roots()));
        Assert.Null(Finder().Find(Method(overrun, View(6)), Roots()));
    }

    // V.Low, then V.High's two halves, each through its own field address.
    private static IEnumerable<(CilInstruction, CliValueKind[])> NestedStores(EntityKey first, EntityKey second)
    {
        yield return (I(0, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), Empty);
        yield return (I(1, CilOperation.LoadInt64), Address);
        yield return (I(2, CilOperation.StoreField, new CilOperand.Entity(Low)), AddressAndLong);
        var at = 3;
        foreach (var field in new[] { first, second })
        {
            yield return (I(at, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), Empty);
            yield return (I(at + 1, CilOperation.LoadFieldAddress, new CilOperand.Entity(High)), Address);
            yield return (I(at + 2, CilOperation.LoadInt32), Address);
            yield return (I(at + 3, CilOperation.StoreField, new CilOperand.Entity(field)), AddressAndInt);
            at += 4;
        }
    }

    // ldloc V before the return reads V whole; only V's address may reach a field load.
    [Fact]
    public void AWholeReadBeforeTheReturnKeepsNoLocal()
    {
        (CilInstruction, CliValueKind[])[] body =
        [
            (I(0, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), Empty), (I(1, CilOperation.InitializeObject), Address),
            (I(2, CilOperation.LoadLocal, new CilOperand.Index(0)), Empty),
            (I(3, CilOperation.LoadField, new CilOperand.Entity(Low)), [CliValueKind.ValueType]),
            (I(4, CilOperation.Pop), [CliValueKind.I8]),
        ];

        Assert.Null(Finder().Find(Method(body, View(5)), Roots()));
    }

    // Another block reads V: in the frame it reads zero, in the caller's buffer whatever was there.
    [Fact]
    public void ALocalAnotherBlockReadsIsNotKept()
    {
        (CilInstruction, CliValueKind[])[] body =
        [
            (I(0, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), Empty), (I(1, CilOperation.InitializeObject), Address),
        ];
        var method = WithBlock(Method(body, View(2)),
            [I(100, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), I(101, CilOperation.LoadField, new CilOperand.Entity(Low)),
                I(102, CilOperation.Pop), I(103, CilOperation.LoadNull)],
            I(104, CilOperation.Throw));

        Assert.Null(Finder().Find(method, Roots()));
    }

    // A block that falls through into the return (V untouched there) is no second return.
    [Fact]
    public void ABlockThatFallsThroughIsNoReturn()
    {
        (CilInstruction, CliValueKind[])[] body =
        [
            (I(0, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), Empty), (I(1, CilOperation.InitializeObject), Address),
        ];
        var method = WithBlock(Method(body, View(2)), [I(100, CilOperation.Nop)], new StructuredFallthroughExit(new(0)), 101);

        Assert.Equal(new ReturnBufferLocal(0, 4, 5), Finder().Find(method, Roots()));
    }

    // A block that throws (V untouched there) is no second return.
    [Fact]
    public void AThrowingBlockIsNoReturn()
    {
        (CilInstruction, CliValueKind[])[] body =
        [
            (I(0, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), Empty), (I(1, CilOperation.InitializeObject), Address),
        ];
        var method = WithBlock(Method(body, View(2)), [I(100, CilOperation.LoadNull)], I(101, CilOperation.Throw));

        Assert.Equal(new ReturnBufferLocal(0, 4, 5), Finder().Find(method, Roots()));
    }

    // A reference local viewed as the returned struct holds a reference, not the struct's bytes.
    [Fact]
    public void AReferenceLocalViewedAsTheStructIsNotKept()
    {
        var reference = CliTypeIdentity.Named(Program, "", "Box", isValueType: false);
        (CilInstruction, CliValueKind[])[] body =
        [
            (I(0, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), Empty), (I(1, CilOperation.InitializeObject), Address),
        ];

        Assert.Null(Finder().Find(Method(body, View(2, from: reference), local: reference), Roots()));
    }

    // A method returning a reference has no return buffer.
    [Fact]
    public void AMethodReturningAReferenceKeepsNoLocal()
    {
        var reference = CliTypeIdentity.Named(Program, "", "Box", isValueType: false);

        Assert.Null(Finder().Find(Method([.. Stores(High), (I(6, CilOperation.LoadLocal, new CilOperand.Index(0)), Empty)], reference),
            Roots()));
    }

    // A body with no instance to close its local's type names it open: the rule does not guess its layout.
    [Fact]
    public void AnOpenLocalWithNoInstanceIsNotKept()
    {
        var parameter = CliTypeIdentity.GenericParameter(method: false, 0);

        Assert.Null(Finder().Find(Method([.. Stores(High), (I(6, CilOperation.LoadLocal, new CilOperand.Index(0)), Empty)], Impl,
            local: parameter), Roots()));
    }

    // Fields named by instance (as the compiler's own bodies name them) write V as fields named by token do.
    [Fact]
    public void FieldsNamedByInstanceWriteTheirBytes()
    {
        static CilOperand Named(EntityKey key) => new CilOperand.FieldInstance(
            new(new(key, TypeKey, "F", CliValueKind.I8, IsStatic: false), Impl, CliTypeIdentity.Primitive("i8", CliValueKind.I8)));
        (CilInstruction, CliValueKind[])[] body =
        [
            (I(0, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), Empty), (I(1, CilOperation.LoadInt64), Address),
            (I(2, CilOperation.StoreField, Named(Low)), AddressAndLong),
            (I(3, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), Empty), (I(4, CilOperation.LoadInt64), Address),
            (I(5, CilOperation.StoreField, Named(High)), AddressAndLong),
        ];

        Assert.Equal(new ReturnBufferLocal(0, 8, 9), Finder().Find(Method(body, View(6)), Roots()));
    }

    // ldfld may name a static field through V's address; it writes no byte of V, so V stays unwritten and in the frame.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AStaticFieldThroughVsAddressKeepsNoLocal(bool byInstance)
    {
        CilOperand shared = byInstance
            ? new CilOperand.FieldInstance(new(new(Shared, TypeKey, "S", CliValueKind.I8, IsStatic: true), Impl,
                CliTypeIdentity.Primitive("i8", CliValueKind.I8)))
            : new CilOperand.Entity(Shared);
        (CilInstruction, CliValueKind[])[] body =
        [
            (I(0, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), Empty), (I(1, CilOperation.InitializeObject), Address),
            (I(2, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), Empty), (I(3, CilOperation.LoadInt64), Address),
            (I(4, CilOperation.StoreField, shared), AddressAndLong),
        ];

        Assert.Null(Finder().Find(Method(body, View(5)), Roots()));
    }

    // One returning block: a method with another return keeps its local in the frame.
    [Fact]
    public void AMethodWithTwoReturnsKeepsNoLocal()
    {
        (CilInstruction, CliValueKind[])[] body =
        [
            (I(0, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), Empty), (I(1, CilOperation.InitializeObject), Address),
        ];
        var method = WithBlock(Method(body, View(2)), [I(100, CilOperation.LoadLocal, new CilOperand.Index(1))],
            I(101, CilOperation.Return));

        Assert.Null(Finder().Find(method, Roots()));
    }

    // A field store past V's end (Big's Tail into a 16-byte Impl) is not V's.
    [Fact]
    public void AStorePastTheLocalsEndKeepsNoLocal()
    {
        (CilInstruction, CliValueKind[])[] body =
        [
            (I(0, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), Empty), (I(1, CilOperation.LoadInt64), Address),
            (I(2, CilOperation.StoreField, new CilOperand.Entity(Low)), AddressAndLong),
            (I(3, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), Empty), (I(4, CilOperation.LoadInt64), Address),
            (I(5, CilOperation.StoreField, new CilOperand.Entity(High)), AddressAndLong),
            (I(6, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), Empty), (I(7, CilOperation.LoadInt64), Address),
            (I(8, CilOperation.StoreField, new CilOperand.Entity(Tail)), AddressAndLong),
        ];

        Assert.Null(Finder().Find(Method(body, View(9)), Roots()));
    }

    // ldloca V; calli; stfld: how many values calli pops is unknown, so the address's consumer is.
    [Fact]
    public void AnInstructionOfUnknownEffectKeepsNoLocal()
    {
        (CilInstruction, CliValueKind[])[] body =
        [
            (I(0, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), Empty), (I(1, CilOperation.InitializeObject), Address),
            (I(2, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), Empty), (I(3, CilOperation.LoadNull), Address),
            (I(4, CilOperation.CallIndirect), TwoAddresses), (I(5, CilOperation.StoreField, new CilOperand.Entity(Low)), AddressAndLong),
        ];

        Assert.Null(Finder().Find(Method(body, View(6)), Roots()));
    }

    [Fact]
    public void ALocalASafepointHoldsIsNotKept()
    {
        var held = new MethodRootMap(EntryKey, ImmutableDictionary<RootSource, int>.Empty.Add(new(RootSourceKind.Local, 0, 0), 0),
            ImmutableDictionary<int, SafepointRootMap>.Empty.Add(0, new(0, [new(RootSourceKind.Local, 0, 0)], [])));

        Assert.Null(Finder().Find(Method(Stores(High), View()), held));
    }

    // An argument root with V's index is not V.
    [Fact]
    public void AnArgumentASafepointHoldsIsNotV()
    {
        var held = new MethodRootMap(EntryKey, ImmutableDictionary<RootSource, int>.Empty.Add(new(RootSourceKind.Argument, 0, 0), 0),
            ImmutableDictionary<int, SafepointRootMap>.Empty.Add(0, new(0, [new(RootSourceKind.Argument, 0, 0)], [])));

        Assert.Equal(new ReturnBufferLocal(0, 8, 9), Finder().Find(Method(Stores(High), View()), held));
    }

    // The placement rule alone, with stub collaborators: the reader's local is placed only when the fill prover says it
    // is filled, and the prover is not asked when the reader finds none or another block names it.
    [Fact]
    public void ALocalTheReaderDoesNotFindIsNotPlaced()
    {
        var fills = new StubFills(true);

        Assert.Null(new ReturnBufferLocalFinder(new StubReader(null), fills).Find(Method(Stores(High), View()), Roots()));
        Assert.Null(fills.Asked);
    }

    // The prover judges the reader's local, from the start of the block to the reader's tail, as the reader's type.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ALocalIsPlacedOnlyWhenTheProverSaysItIsFilled(bool filled)
    {
        var fills = new StubFills(filled);
        var found = new ReturnBufferLocalFinder(new StubReader(new(0, 6, 8, Big)), fills).Find(Method(Stores(High), View()), Roots());

        Assert.Equal(filled ? new ReturnBufferLocal(0, 8, 9) : null, found);
        Assert.Equal((0, 6, Big), fills.Asked);
    }

    [Fact]
    public void ALocalAnotherBlockNamesIsNotPlaced()
    {
        var fills = new StubFills(true);
        var method = WithBlock(Method(Stores(High), View()), [I(100, CilOperation.LoadLocal, new CilOperand.Index(0)), I(101, CilOperation.Pop),
            I(102, CilOperation.LoadNull)], I(103, CilOperation.Throw));

        Assert.Null(new ReturnBufferLocalFinder(new StubReader(new(0, 6, 8, Impl)), fills).Find(method, Roots()));
        Assert.Null(fills.Asked);
    }

    // ldloca V; stfld Low; ldloca V; stfld <high>: the stores, offsets 0 through 5.
    private static (CilInstruction, CliValueKind[])[] Stores(EntityKey high) =>
    [
        (I(0, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), Empty), (I(1, CilOperation.LoadInt64), Address),
        (I(2, CilOperation.StoreField, new CilOperand.Entity(Low)), AddressAndLong),
        (I(3, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), Empty), (I(4, CilOperation.LoadInt64), Address),
        (I(5, CilOperation.StoreField, new CilOperand.Entity(high)), AddressAndLong),
    ];

    // ldloca V; call Unsafe.As<from, to>; ldobj Pub, from the given offset.
    private static (CilInstruction, CliValueKind[])[] View(int at = 6, CliTypeIdentity? from = null, CliTypeIdentity? to = null,
        EntityKey? call = null)
    {
        var definition = new MethodDefinitionModel(call ?? AsKey, TypeKey, "As", true, new MethodSignatureModel(Pub, []), 1);
        var view = new MethodInstanceModel(definition, Value("Unsafe"), [from ?? Impl, to ?? Pub], definition.Signature);
        return
        [
            (I(at, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), Empty),
            (I(at + 1, CilOperation.Call, new CilOperand.MethodInstance(view)), Address),
            (I(at + 2, CilOperation.LoadObject), Address),
        ];
    }

    private static StructuredMethod Method((CilInstruction, CliValueKind[])[] body, (CilInstruction, CliValueKind[])[] tail,
        CliTypeIdentity? local = null) => Method([.. body, .. tail], Pub, local);

    // One block of these instructions, each entered with its stack, that returns the given type (the return, right after
    // the last of them, entered with one value type). Local 0 is the returned one (Impl unless given), local 1 a Holder.
    private static StructuredMethod Method((CilInstruction Instruction, CliValueKind[] Stack)[] body, CliTypeIdentity returned,
        CliTypeIdentity? local = null)
    {
        ImmutableArray<CilInstruction> instructions = [.. body.Select(entry => entry.Instruction)];
        var ret = I(instructions[^1].Offset + 1, CilOperation.Return);
        var definition = new MethodDefinitionModel(EntryKey, TypeKey, "Make", true, new MethodSignatureModel(returned, []), 1);
        var block = new StructuredBlockDefinition(new(0), 0, instructions, [], new StructuredTerminalExit(ret)) { EndOffset = ret.Offset + 1 };
        var entries = body.Select(entry => (entry.Instruction.Offset, Stack: entry.Stack.ToImmutableArray()))
            .Append((ret.Offset, Stack: ImmutableArray.Create(CliValueKind.ValueType)))
            .ToImmutableDictionary(pair => pair.Offset, pair => pair.Stack);
        return new StructuredMethod(new(definition, null, 2, [CliValueKind.ValueType, CliValueKind.ValueType], [local ?? Impl, Holder],
                [.. instructions, ret]), new(0),
            ImmutableDictionary<StructuredBlockId, StructuredBlockDefinition>.Empty.Add(block.Id, block), StructuredSequence.Empty, [], [], [])
        {
            InstructionEntryStacks = entries,
        };
    }

    // The method with one more block of these instructions, ending in the given exit.
    private static StructuredMethod WithBlock(StructuredMethod method, ImmutableArray<CilInstruction> instructions, CilInstruction exit) =>
        WithBlock(method, instructions, new StructuredTerminalExit(exit), exit.Offset + 1);

    private static StructuredMethod WithBlock(StructuredMethod method, ImmutableArray<CilInstruction> instructions,
        StructuredBlockExit exit, int end)
    {
        var block = new StructuredBlockDefinition(new(1), instructions[0].Offset, instructions, [], exit) { EndOffset = end };
        return method with { Blocks = method.Blocks.Add(block.Id, block) };
    }

    private static MethodRootMap Roots() => new(EntryKey, ImmutableDictionary<RootSource, int>.Empty, ImmutableDictionary<int, SafepointRootMap>.Empty);

    private static CliTypeIdentity Value(string name) => CliTypeIdentity.Named(Program, "", name, isValueType: true);

    private static ReturnBufferLocalFinder Finder(CliTypeIdentity? read = null)
    {
        var fixture = new Fixture(read ?? Pub);
        var uses = new ReturnBufferAddressUseClassifier(new InstanceFieldPlaceReader(fixture, fixture));
        return new ReturnBufferLocalFinder(new ReturnedLocalReader(fixture, fixture, fixture),
            new ReturnedLocalFillProver(new InstructionStackEffectResolver(fixture), uses, fixture));
    }

    private sealed class StubReader(ReturnedLocal? local) : IReturnedLocalReader
    {
        public ReturnedLocal? Read(StructuredMethod method, ImmutableArray<CilInstruction> instructions, CliTypeIdentity returnType) => local;
    }

    // Answers filled or not, and records the local, tail and type it was asked about.
    private sealed class StubFills(bool filled) : IReturnedLocalFillProver
    {
        public (int Local, int Tail, CliTypeIdentity Type)? Asked { get; private set; }

        public bool Fills(StructuredMethod method, ImmutableArray<CilInstruction> instructions, int local, int tail, CliTypeIdentity type)
        {
            Asked = (local, tail, type);
            return filled;
        }
    }

    // Impl, Pub and Held are 16 bytes, Big 24; Held holds a reference. Low is bytes 0-7, LowHalf 0-3, High 8-15, HighHalf
    // 8-11, Tail Big's 16-23, InnerLow and InnerHigh bytes 0-3 and 4-7 of High's 8-byte struct, and RefField a
    // Holder's; Shared is static. Unsafe.As is AsKey; AsRefKey is Unsafe.AsRef. An ldobj reads the given type.
    private sealed class Fixture(CliTypeIdentity read) :
        IRuntimeIntrinsicRegistry, IFieldRepository, IInstanceFieldLayoutProvider, IValueLayoutProvider, ICilTypeOperandResolver,
        IMethodRepository
    {
        private static readonly Dictionary<EntityKey, FieldLayout> Fields = new()
        {
            [Low] = new(0) { Size = 8 },
            [High] = new(8) { Size = 8 },
            [HighHalf] = new(8) { Size = 4 },
            [RefField] = new(0) { Size = 8 },
            [LowHalf] = new(0) { Size = 4 },
            [Tail] = new(16) { Size = 8 },
            [InnerLow] = new(0) { Size = 4 },
            [InnerHigh] = new(4) { Size = 4 },
            [Shared] = new(0) { Size = 8 },
        };

        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            intrinsic = method == AsKey ? RuntimeIntrinsic.UnsafeAs : RuntimeIntrinsic.UnsafeAsRef;
            return method == AsKey || method == AsRefKey;
        }

        public FieldDefinitionModel GetField(EntityKey key) => new(key, TypeKey, "F", CliValueKind.I8, IsStatic: key == Shared);

        public FieldLayout GetFieldLayout(FieldInstanceModel field) => GetFieldLayout(field.Definition.Key);

        public FieldLayout GetFieldLayout(EntityKey field) => Fields[field];

        public ValueLayout GetValueLayout(CliTypeIdentity type) =>
            new(type, type == Big ? 24 : 16, 8, type == Held ? [0] : []);

        public CliTypeIdentity Resolve(CilInstruction instruction, MethodInstanceModel? methodInstance) => read;

        // Make() is static, takes nothing and returns an Impl.
        public MethodDefinitionModel GetMethod(EntityKey key) =>
            new(key, TypeKey, "Make", true, new MethodSignatureModel(Impl, []), 1);
    }
}
