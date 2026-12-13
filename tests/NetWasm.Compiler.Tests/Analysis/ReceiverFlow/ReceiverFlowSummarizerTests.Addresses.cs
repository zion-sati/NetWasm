// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.ReceiverFlow;

// Where a body's addresses point and how it uses them: a view of a struct as bytes counts only where it is used other
// than as a typed move's side, and memory read, written or moved as another type is re-typed.
public sealed partial class ReceiverFlowSummarizerTests
{
    private static readonly AssemblyIdentity CoreLib = new("System.Private.CoreLib");
    private static readonly CliTypeIdentity Unsafe = CliTypeIdentity.Named(CoreLib, "System.Runtime.CompilerServices", "Unsafe", false);
    private static readonly CliTypeIdentity SpanHelpers = CliTypeIdentity.Named(CoreLib, "System", "SpanHelpers", false);
    private static readonly CliTypeIdentity Byte = CliTypeIdentity.Primitive("u1", CliValueKind.I4, isValueType: true);
    private static readonly CliTypeIdentity NativeInteger = CliTypeIdentity.Primitive("nativeint", CliValueKind.NativeInt, isValueType: true);
    private static readonly CliTypeIdentity NativeUnsigned = CliTypeIdentity.Primitive("nativeuint", CliValueKind.NativeInt, isValueType: true);
    private static readonly CliTypeIdentity VoidPointer = CliTypeIdentity.UnmanagedPointer(CliTypeIdentity.FromStackKind(CliValueKind.Void));
    private static readonly CliTypeIdentity Frame = CliTypeIdentity.Named(Assembly, "Fixtures", "Frame", true);
    private static readonly CliTypeIdentity Second = CliTypeIdentity.Named(Assembly, "Fixtures", "Second", true);
    private static readonly CliTypeIdentity ByteReference = CliTypeIdentity.ManagedByReference(Byte);
    private static readonly CliTypeIdentity String = CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false);
    private static readonly CliTypeIdentity Items = CliTypeIdentity.Named(Assembly, "Fixtures", "Items", true);
    private static readonly FlowNodeKey ItemsElement = new(FlowNodeKind.Field, "Items._item");

    // Two views of a struct array's elements as bytes, one through a local and one through a join, moved between:
    // no view counts and no memory is re-typed. A move from a null address is typed too.
    [Fact]
    public void ATypedMoveOfViewsViewsNothing()
    {
        var summary = Summarize(Method("Move", 1, true, Void, [CliTypeIdentity.SzArray(Frame), Int32]), [ByteReference], MoveCalls,
            (I(0, CilOperation.LoadArgument, new CilOperand.Index(0)), []),
            (I(1, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), [Reference]),
            (I(2, CilOperation.LoadArrayElementAddress, new CilOperand.TypeIdentity(Frame)), [Reference, CliValueKind.I4]),
            (I(3, CilOperation.Call, new CilOperand.None()), [Address]),
            (I(4, CilOperation.StoreLocal, new CilOperand.Index(0)), [Address]),
            (I(5, CilOperation.LoadLocal, new CilOperand.Index(0)), []),
            (I(6, CilOperation.LoadArgument, new CilOperand.Index(1)), [Address]),
            (I(7, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(13)), [Address, CliValueKind.I4]),
            (I(8, CilOperation.LoadArgument, new CilOperand.Index(0)), [Address]),
            (I(9, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), [Address, Reference]),
            (I(10, CilOperation.LoadArrayElementAddress, new CilOperand.TypeIdentity(Frame)), [Address, Reference, CliValueKind.I4]),
            (I(11, CilOperation.Call, new CilOperand.None()), [Address, Address]),
            (I(12, CilOperation.Branch, new CilOperand.BranchTarget(15)), [Address, Address]),
            (I(13, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), [Address]),
            (I(14, CilOperation.ConvertNativeUInt), [Address, CliValueKind.I4]),
            (I(15, CilOperation.LoadInt32, new CilOperand.ConstantI4(8)), [Address, Address]),
            (I(16, CilOperation.ConvertNativeUInt), [Address, Address, CliValueKind.I4]),
            (I(17, CilOperation.Call, new CilOperand.None()), [Address, Address, NativeInt]),
            (I(18, CilOperation.Return), []));

        Assert.Empty(summary.Views);
        Assert.Empty(summary.Retypings);
    }

    // A view also read through, or given to a call that reads it as bytes, counts, and the struct's memory is re-typed
    // as what it is read as.
    [Fact]
    public void AViewUsedOtherwiseCountsAndRetypesItsMemory()
    {
        var take = Method("Take", 5, true, Void, [ByteReference]);
        var summary = Summarize(Method("Read", 1, true, Void, [CliTypeIdentity.SzArray(Frame)]), [ByteReference],
            instruction => instruction.Offset == 9 ? take : MoveCalls(instruction),
            (I(0, CilOperation.LoadArgument, new CilOperand.Index(0)), []),
            (I(1, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), [Reference]),
            (I(2, CilOperation.LoadArrayElementAddress, new CilOperand.TypeIdentity(Frame)), [Reference, CliValueKind.I4]),
            (I(3, CilOperation.Call, new CilOperand.None()), [Address]),
            (I(4, CilOperation.Duplicate), [Address]),
            (I(5, CilOperation.StoreLocal, new CilOperand.Index(0)), [Address, Address]),
            (I(6, CilOperation.LoadObject, new CilOperand.TypeIdentity(Byte)), [Address]),
            (I(7, CilOperation.Pop), [CliValueKind.I4]),
            (I(8, CilOperation.LoadLocal, new CilOperand.Index(0)), []),
            (I(9, CilOperation.Call, new CilOperand.MethodInstance(take)), [Address]),
            (I(10, CilOperation.Return), []));

        Assert.Equal([Frame], summary.Views);
        Assert.Equal([new MemoryRetyping(new(Frame), Byte, Write: false), new MemoryRetyping(new(Frame), Byte, Write: true)],
            summary.Retypings);
    }

    // A view whose callee is called through its address is a call site the summarizer does not see: it counts at once.
    [Fact]
    public void AViewsFunctionAddressViewsItsStruct()
    {
        var summary = Summarize(Method("Address", 1, true, Void), [], MoveCalls,
            (I(0, CilOperation.LoadFunction, new CilOperand.None()), []),
            (I(1, CilOperation.Pop), [NativeInt]),
            (I(2, CilOperation.Return), []));

        Assert.Equal([Frame], summary.Views);
    }

    // cpblk between structs of two types re-types both sides as blocks; initblk clears and re-types nothing.
    [Fact]
    public void ABlockCopyBetweenTypesRetypesBothSidesAndAClearNeither()
    {
        var summary = Summarize(Method("Blocks", 1, true, Void), [Frame, Second], _ => null,
            (I(0, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), []),
            (I(1, CilOperation.LoadLocalAddress, new CilOperand.Index(1)), [Address]),
            (I(2, CilOperation.LoadInt32, new CilOperand.ConstantI4(8)), [Address, Address]),
            (I(3, CilOperation.CopyBlock), [Address, Address, CliValueKind.I4]),
            (I(4, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), []),
            (I(5, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), [Address]),
            (I(6, CilOperation.LoadInt32, new CilOperand.ConstantI4(8)), [Address, CliValueKind.I4]),
            (I(7, CilOperation.InitializeBlock), [Address, CliValueKind.I4, CliValueKind.I4]),
            (I(8, CilOperation.LoadLocalAddress, new CilOperand.Index(1)), []),
            (I(9, CilOperation.InitializeObject, new CilOperand.TypeIdentity(Second)), [Address]),
            (I(10, CilOperation.Return), []));

        Assert.Equal([
            new MemoryRetyping(new(Second), null, Write: false, Block: true),
            new MemoryRetyping(new(Frame), null, Write: true, Block: true),
        ], summary.Retypings);
    }

    // A reference location read and written as a number through Unsafe.As (Unsafe.As<HA, nint>(ref h) =
    // Unsafe.As<object, nint>(ref other)) re-types each location: its node with the number's type.
    [Fact]
    public void AReferenceLocationAccessedAsANumberIsRetyped()
    {
        var asNumber = Generic("As", 2, ByteReference, [ObjectReference], [Object, Byte]);
        var summary = Summarize(Method("Copy", 1, true, Void), [Holder, Object], _ => asNumber,
            (I(0, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), []),
            (I(1, CilOperation.Call, new CilOperand.MethodInstance(asNumber)), [Address]),
            (I(2, CilOperation.LoadLocalAddress, new CilOperand.Index(1)), [Address]),
            (I(3, CilOperation.Call, new CilOperand.MethodInstance(asNumber)), [Address, Address]),
            (I(4, CilOperation.LoadObject, new CilOperand.TypeIdentity(Byte)), [Address, Address]),
            (I(5, CilOperation.StoreObject, new CilOperand.TypeIdentity(Byte)), [Address, CliValueKind.I4]),
            (I(6, CilOperation.Return), []));

        var caller = summary.Retypings[0].Memory.Location!.Value.Owner;
        Assert.Equal([
            new MemoryRetyping(new(Object, new FlowNodeKey(FlowNodeKind.Local, caller, 1)), Byte, Write: false),
            new MemoryRetyping(new(Holder, new FlowNodeKey(FlowNodeKind.Local, caller, 0)), Byte, Write: true),
        ], summary.Retypings);
    }

    // A struct's memory viewed as a reference (Unsafe.As<Frame, object>) is read and written as one: a load through the
    // view reads the data references location, which is claimed for the reference type, and the struct is re-typed.
    [Fact]
    public void AStructViewedAsAReferenceIsTheDataReferencesLocation()
    {
        var asReference = Generic("As", 2, ObjectReference, [CliTypeIdentity.ManagedByReference(Frame)], [Frame, Object]);
        var summary = Summarize(Method("View", 1, true, Object), [Frame], _ => asReference,
            (I(0, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), []),
            (I(1, CilOperation.Call, new CilOperand.MethodInstance(asReference)), [Address]),
            (I(2, CilOperation.LoadObject, new CilOperand.TypeIdentity(Object)), [Address]),
            (I(3, CilOperation.Return), [Reference]));

        Assert.Contains((Object, FlowNodeKey.DataReferences), summary.Reinterpretations);
        Assert.Contains(summary.Edges, edge => edge.Source is FlowSource.Node { Key.Kind: FlowNodeKind.DataReferences } &&
            edge.Target.Kind == FlowNodeKind.Return);
        Assert.Equal([new MemoryRetyping(new(Frame), Object, Write: false), new MemoryRetyping(new(Frame), Object, Write: true)],
            summary.Retypings);
    }

    // An inline array of references viewed as its element (InlineArrayAsSpan's Unsafe.As<Items, object>) is the address
    // of its element field: a store through the view writes the field, a load reads it, and the array is no data. Viewed
    // as a reference of another type, it is the data references location's as any struct is.
    [Fact]
    public void AnInlineArrayViewedAsItsElementIsItsFieldsAddress()
    {
        var asElement = Generic("As", 2, ObjectReference, [CliTypeIdentity.ManagedByReference(Items)], [Items, Object]);
        var asString = Generic("As", 3, CliTypeIdentity.ManagedByReference(String), [CliTypeIdentity.ManagedByReference(Items)],
            [Items, String]);
        var summary = Summarize(Method("Element", 1, true, Object, Object), [Items],
            instruction => instruction.Offset == 7 ? asString : asElement,
            (I(0, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), []),
            (I(1, CilOperation.Call, new CilOperand.MethodInstance(asElement)), [Address]),
            (I(2, CilOperation.LoadArgument, new CilOperand.Index(0)), [Address]),
            (I(3, CilOperation.StoreObject, new CilOperand.TypeIdentity(Object)), [Address, Reference]),
            (I(4, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), []),
            (I(5, CilOperation.Call, new CilOperand.MethodInstance(asElement)), [Address]),
            (I(6, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), [Address]),
            (I(7, CilOperation.Call, new CilOperand.MethodInstance(asString)), [Address, Address]),
            (I(8, CilOperation.Pop), [Address, Address]),
            (I(9, CilOperation.LoadObject, new CilOperand.TypeIdentity(Object)), [Address]),
            (I(10, CilOperation.Return), [Reference]));

        Assert.Contains(summary.Edges, edge => edge.Source is FlowSource.Node { Key.Kind: FlowNodeKind.Parameter } &&
            edge.Target == ItemsElement);
        Assert.Contains(summary.Edges, edge => edge.Source is FlowSource.Node { Key: var key } && key == ItemsElement &&
            edge.Target.Kind == FlowNodeKind.Return);
        Assert.Equal([(String, FlowNodeKey.DataReferences)], summary.Reinterpretations);
        Assert.All(summary.Retypings, retyping => Assert.Equal(String, retyping.As));
    }

    // An element's address kept in a by-reference local of the element type is read and written as that type: no
    // memory is re-typed, as it would be if the address left the body as a pointer. Written through the local as a
    // number, the local's location is re-typed, so what is written there as data still reaches the data references
    // location's readers.
    [Fact]
    public void AnAddressKeptInAByReferenceVariableIsAccessedAsItsElement()
    {
        var summary = Summarize(Method("RefElement", 1, true, Object, CliTypeIdentity.SzArray(Object)), [ObjectReference], _ => null,
            (I(0, CilOperation.LoadArgument, new CilOperand.Index(0)), []),
            (I(1, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), [Reference]),
            (I(2, CilOperation.LoadArrayElementAddress, new CilOperand.TypeIdentity(Object)), [Reference, CliValueKind.I4]),
            (I(3, CilOperation.StoreLocal, new CilOperand.Index(0)), [Address]),
            (I(4, CilOperation.LoadLocal, new CilOperand.Index(0)), []),
            (I(5, CilOperation.LoadObject, new CilOperand.TypeIdentity(Object)), [Address]),
            (I(6, CilOperation.Return), [Reference]));

        Assert.Empty(summary.Retypings);

        var asNumber = Generic("As", 4, CliTypeIdentity.ManagedByReference(NativeInteger), [ObjectReference], [Object, NativeInteger]);
        var written = Summarize(Method("WriteElement", 2, true, Void, CliTypeIdentity.SzArray(Object)), [ObjectReference],
            _ => asNumber,
            (I(0, CilOperation.LoadArgument, new CilOperand.Index(0)), []),
            (I(1, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), [Reference]),
            (I(2, CilOperation.LoadArrayElementAddress, new CilOperand.TypeIdentity(Object)), [Reference, CliValueKind.I4]),
            (I(3, CilOperation.StoreLocal, new CilOperand.Index(0)), [Address]),
            (I(4, CilOperation.LoadLocal, new CilOperand.Index(0)), []),
            (I(5, CilOperation.Call, new CilOperand.MethodInstance(asNumber)), [Address]),
            (I(6, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), [Address]),
            (I(7, CilOperation.ConvertNativeInt), [Address, CliValueKind.I4]),
            (I(8, CilOperation.StoreObject, new CilOperand.TypeIdentity(NativeInteger)), [Address, NativeInt]),
            (I(9, CilOperation.Return), []));

        var retyping = Assert.Single(written.Retypings);
        Assert.Equal((Object, NativeInteger, true), (retyping.Memory.Type, retyping.As, retyping.Write));
        Assert.Equal(FlowNodeKind.ReferentWrite, retyping.Memory.Location?.Kind);
    }

    // A number's own address read as a reference reads the data references location, and a reference copied to it
    // (cpobj) reaches the location. A struct's address read as a reference reads the struct's memory, not the location;
    // a copy to an address the body does not name, or of a type the operand does not give, flows nothing.
    [Fact]
    public void AnAddressOfDataReadOrCopiedAsAReferenceIsTheDataReferencesLocation()
    {
        var summary = Summarize(Method("Data", 1, true, Void), [NativeInteger, Object, Frame], _ => null,
            (I(0, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), []),
            (I(1, CilOperation.LoadObject, new CilOperand.TypeIdentity(Object)), [Address]),
            (I(2, CilOperation.StoreLocal, new CilOperand.Index(1)), [Reference]),
            (I(3, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), []),
            (I(4, CilOperation.LoadLocalAddress, new CilOperand.Index(1)), [Address]),
            (I(5, CilOperation.CopyObject, new CilOperand.TypeIdentity(Object)), [Address, Address]),
            (I(6, CilOperation.LoadNull), []),
            (I(7, CilOperation.LoadLocalAddress, new CilOperand.Index(1)), [Reference]),
            (I(8, CilOperation.CopyObject, new CilOperand.TypeIdentity(Object)), [Reference, Address]),
            (I(9, CilOperation.LoadLocalAddress, new CilOperand.Index(2)), []),
            (I(10, CilOperation.LoadObject, new CilOperand.TypeIdentity(Object)), [Address]),
            (I(11, CilOperation.Pop), [Reference]),
            (I(12, CilOperation.LoadLocalAddress, new CilOperand.Index(1)), []),
            (I(13, CilOperation.LoadLocalAddress, new CilOperand.Index(1)), [Address]),
            (I(14, CilOperation.CopyObject), [Address, Address]),
            (I(15, CilOperation.Return), []));

        var data = FlowNodeKey.DataReferences;
        static bool IsLocal(FlowNodeKey key) => key is { Kind: FlowNodeKind.Local, Index: 1 };
        Assert.Equal([(Object, data)], summary.Reinterpretations);
        Assert.Contains(summary.Edges, edge => edge.Source is FlowSource.Node { Key: var key } && key == data && IsLocal(edge.Target));
        Assert.Contains(summary.Edges, edge => edge.Source is FlowSource.Node { Key: var key } && IsLocal(key) && edge.Target == data);
        Assert.DoesNotContain(summary.Edges, edge => edge.Source is FlowSource.Node { Key: var key } && IsLocal(key) &&
            edge.Target != data);
    }

    // An address of a generic parameter's type points into memory the body does not name: read as a byte, it re-types
    // nothing, where an address of a struct is re-typed; a reference loaded through it is a top bounded by its type.
    [Fact]
    public void AnAddressOfAGenericParametersTypeIsNoKnownMemory()
    {
        var parameter = CliTypeIdentity.ManagedByReference(CliTypeIdentity.GenericParameter(false, 0));
        var summary = Summarize(Method("Generic", 1, true, Void, [parameter, CliTypeIdentity.ManagedByReference(Frame)]),
            [Byte, Object], _ => null,
            (I(0, CilOperation.LoadArgument, new CilOperand.Index(0)), []),
            (I(1, CilOperation.LoadObject, new CilOperand.TypeIdentity(Byte)), [Address]),
            (I(2, CilOperation.StoreLocal, new CilOperand.Index(0)), [CliValueKind.I4]),
            (I(3, CilOperation.LoadArgument, new CilOperand.Index(1)), []),
            (I(4, CilOperation.LoadObject, new CilOperand.TypeIdentity(Byte)), [Address]),
            (I(5, CilOperation.StoreLocal, new CilOperand.Index(0)), [CliValueKind.I4]),
            (I(6, CilOperation.LoadArgument, new CilOperand.Index(0)), []),
            (I(7, CilOperation.LoadObject, new CilOperand.TypeIdentity(Object)), [Address]),
            (I(8, CilOperation.StoreLocal, new CilOperand.Index(1)), [Reference]),
            (I(9, CilOperation.Return), []));

        var retyping = Assert.Single(summary.Retypings);
        Assert.Equal((Frame, Byte, false), (retyping.Memory.Type, retyping.As, retyping.Write));
        Assert.Contains(summary.Edges, edge => Cause(edge) == "load through an address of unknown origin");
        Assert.Empty(summary.Reinterpretations);
    }

    // A constrained GetType reads the value at its address as the constrained type: a reference local read as its own
    // type is no re-typing, and a struct's bytes read as the struct are one.
    [Fact]
    public void AConstrainedGetTypeReadsTheValueAtItsAddress()
    {
        var summary = Summarize(Method("TypeOf", 1, true, Void), [Object, Byte], _ => null,
            (I(0, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), []),
            (I(1, CilOperation.GetObjectType, new CilOperand.TypeIdentity(Object)), [Address]),
            (I(2, CilOperation.Pop), [Reference]),
            (I(3, CilOperation.LoadLocalAddress, new CilOperand.Index(1)), []),
            (I(4, CilOperation.GetObjectType, new CilOperand.TypeIdentity(Frame)), [Address]),
            (I(5, CilOperation.Pop), [Reference]),
            (I(6, CilOperation.Return), []));

        var retyping = Assert.Single(summary.Retypings);
        Assert.Equal((Byte, Frame, false), (retyping.Memory.Type, retyping.As, retyping.Write));
    }

    // A struct probed for null as a byte (the load dropped at once) is not read as data; a byte the body keeps is.
    [Fact]
    public void ALoadDroppedAtOnceReadsNoMemory()
    {
        var summary = Summarize(Method("Probe", 1, true, Int32, CliTypeIdentity.ManagedByReference(Frame)), [], _ => null,
            (I(0, CilOperation.LoadArgument, new CilOperand.Index(0)), []),
            (I(1, CilOperation.LoadObject, new CilOperand.TypeIdentity(Byte)), [Address]),
            (I(2, CilOperation.Pop), [CliValueKind.I4]),
            (I(3, CilOperation.LoadArgument, new CilOperand.Index(0)), []),
            (I(4, CilOperation.LoadObject, new CilOperand.TypeIdentity(Byte)), [Address]),
            (I(5, CilOperation.Return), [CliValueKind.I4]));

        Assert.Equal([new MemoryRetyping(new(Frame), Byte, Write: false)], summary.Retypings);
        Assert.Empty(DroppedLoads.Of([I(0, CilOperation.LoadObject, new CilOperand.TypeIdentity(Byte))]));
        Assert.Empty(DroppedLoads.Of([I(0, CilOperation.LoadArgument, new CilOperand.Index(0)), I(1, CilOperation.Pop)]));
    }

    // Unsafe.Read and Write of a reference through a pointer read and write the data references location; ReadUnaligned
    // and WriteUnaligned of a struct through bytes re-type the bytes; Copy between a struct and a pointer re-types the
    // struct as a block; a reference copied (cpobj) from a pointer reaches its destination from the data location, and
    // the destination is re-typed as a block.
    [Fact]
    public void UnsafeReadsWritesAndCopiesAreAccessesAndMoves()
    {
        var read = Generic("Read", 2, Object, [VoidPointer], [Object]);
        var write = Generic("Write", 3, Void, [VoidPointer, Object], [Object]);
        var readUnaligned = Generic("ReadUnaligned", 4, Frame, [ByteReference], [Frame]);
        var writeUnaligned = Generic("WriteUnaligned", 5, Void, [ByteReference, Frame], [Frame]);
        var copy = Generic("Copy", 6, Void, [VoidPointer, CliTypeIdentity.ManagedByReference(Frame)], [Frame]);
        var summary = Summarize(Method("Unsafe", 1, true, Void, [VoidPointer, Object]), [Byte, Frame, Object], instruction =>
            instruction.Offset switch
            {
                1 => read,
                5 => write,
                7 => readUnaligned,
                11 => writeUnaligned,
                14 => copy,
                _ => null,
            },
            (I(0, CilOperation.LoadArgument, new CilOperand.Index(0)), []),
            (I(1, CilOperation.Call, new CilOperand.MethodInstance(read)), [NativeInt]),
            (I(2, CilOperation.Pop), [Reference]),
            (I(3, CilOperation.LoadArgument, new CilOperand.Index(0)), []),
            (I(4, CilOperation.LoadArgument, new CilOperand.Index(1)), [NativeInt]),
            (I(5, CilOperation.Call, new CilOperand.MethodInstance(write)), [NativeInt, Reference]),
            (I(6, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), []),
            (I(7, CilOperation.Call, new CilOperand.MethodInstance(readUnaligned)), [Address]),
            (I(8, CilOperation.Pop), [CliValueKind.ValueType]),
            (I(9, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), []),
            (I(10, CilOperation.LoadLocal, new CilOperand.Index(1)), [Address]),
            (I(11, CilOperation.Call, new CilOperand.MethodInstance(writeUnaligned)), [Address, CliValueKind.ValueType]),
            (I(12, CilOperation.LoadArgument, new CilOperand.Index(0)), []),
            (I(13, CilOperation.LoadLocalAddress, new CilOperand.Index(1)), [NativeInt]),
            (I(14, CilOperation.Call, new CilOperand.MethodInstance(copy)), [NativeInt, Address]),
            (I(15, CilOperation.LoadLocalAddress, new CilOperand.Index(2)), []),
            (I(16, CilOperation.LoadArgument, new CilOperand.Index(0)), [Address]),
            (I(17, CilOperation.CopyObject, new CilOperand.TypeIdentity(Object)), [Address, NativeInt]),
            (I(18, CilOperation.Return), []));

        Assert.Contains((Object, FlowNodeKey.DataReferences), summary.Reinterpretations);
        Assert.Contains(summary.Edges, edge => edge.Source is FlowSource.Node { Key.Kind: FlowNodeKind.Parameter, Key.Index: 1 } &&
            edge.Target.Kind == FlowNodeKind.DataReferences);
        Assert.Contains(summary.Edges, edge => edge.Source is FlowSource.Node { Key.Kind: FlowNodeKind.DataReferences } &&
            edge.Target is { Kind: FlowNodeKind.Local, Index: 2 });
        var caller = summary.Retypings[^1].Memory.Location!.Value.Owner;
        Assert.Equal([
            new MemoryRetyping(new(Byte), Frame, Write: false),
            new MemoryRetyping(new(Byte), Frame, Write: true),
            new MemoryRetyping(new(Frame), null, Write: false, Block: true),
            new MemoryRetyping(new(Object, new FlowNodeKey(FlowNodeKind.Local, caller, 2)), null, Write: true, Block: true),
        ], summary.Retypings);
    }

    // A struct array's element offset by bytes (Unsafe.AddByteOffset) or by address arithmetic is entered off its
    // values' boundaries: a move of the struct from it moves bytes, bridged both ways. Offset by whole values (Unsafe.Add
    // of the struct), the move is typed.
    [Fact]
    public void AnAddressOffsetOffItsValuesBoundariesMovesBytes()
    {
        var reference = CliTypeIdentity.ManagedByReference(Frame);
        var byteOffset = Generic("AddByteOffset", 7, reference, [reference, NativeInteger], [Frame]);
        var add = Generic("Add", 8, reference, [reference, NativeInteger], [Frame]);
        var copy = Generic("CopyBlock", 9, Void, [ByteReference, ByteReference, Int32], []);
        var summary = Summarize(Method("Shift", 1, true, Void, [CliTypeIdentity.SzArray(Frame), CliTypeIdentity.SzArray(Second)]),
            [], instruction => instruction.Offset switch
            {
                8 => byteOffset,
                16 => add,
                10 or 21 or 32 => copy,
                _ => null,
            },
            (I(0, CilOperation.LoadArgument, new CilOperand.Index(0)), []),
            (I(1, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), [Reference]),
            (I(2, CilOperation.LoadArrayElementAddress, new CilOperand.TypeIdentity(Frame)), [Reference, CliValueKind.I4]),
            (I(3, CilOperation.LoadArgument, new CilOperand.Index(0)), [Address]),
            (I(4, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), [Address, Reference]),
            (I(5, CilOperation.LoadArrayElementAddress, new CilOperand.TypeIdentity(Frame)), [Address, Reference, CliValueKind.I4]),
            (I(6, CilOperation.LoadInt32, new CilOperand.ConstantI4(8)), [Address, Address]),
            (I(7, CilOperation.ConvertNativeInt), [Address, Address, CliValueKind.I4]),
            (I(8, CilOperation.Call, new CilOperand.MethodInstance(byteOffset)), [Address, Address, NativeInt]),
            (I(9, CilOperation.LoadInt32, new CilOperand.ConstantI4(8)), [Address, Address]),
            (I(10, CilOperation.Call, new CilOperand.MethodInstance(copy)), [Address, Address, CliValueKind.I4]),
            (I(11, CilOperation.LoadArgument, new CilOperand.Index(0)), []),
            (I(12, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), [Reference]),
            (I(13, CilOperation.LoadArrayElementAddress, new CilOperand.TypeIdentity(Frame)), [Reference, CliValueKind.I4]),
            (I(14, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), [Address]),
            (I(15, CilOperation.ConvertNativeInt), [Address, CliValueKind.I4]),
            (I(16, CilOperation.Call, new CilOperand.MethodInstance(add)), [Address, NativeInt]),
            (I(17, CilOperation.LoadArgument, new CilOperand.Index(0)), [Address]),
            (I(18, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), [Address, Reference]),
            (I(19, CilOperation.LoadArrayElementAddress, new CilOperand.TypeIdentity(Frame)), [Address, Reference, CliValueKind.I4]),
            (I(20, CilOperation.LoadInt32, new CilOperand.ConstantI4(8)), [Address, Address]),
            (I(21, CilOperation.Call, new CilOperand.MethodInstance(copy)), [Address, Address, CliValueKind.I4]),
            (I(22, CilOperation.LoadArgument, new CilOperand.Index(1)), []),
            (I(23, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), [Reference]),
            (I(24, CilOperation.LoadArrayElementAddress, new CilOperand.TypeIdentity(Second)), [Reference, CliValueKind.I4]),
            (I(25, CilOperation.LoadArgument, new CilOperand.Index(1)), [Address]),
            (I(26, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), [Address, Reference]),
            (I(27, CilOperation.LoadArrayElementAddress, new CilOperand.TypeIdentity(Second)), [Address, Reference, CliValueKind.I4]),
            (I(28, CilOperation.LoadInt32, new CilOperand.ConstantI4(8)), [Address, Address]),
            (I(29, CilOperation.Add), [Address, Address, CliValueKind.I4]),
            (I(30, CilOperation.Nop), [Address, Address]),
            (I(31, CilOperation.LoadInt32, new CilOperand.ConstantI4(8)), [Address, Address]),
            (I(32, CilOperation.Call, new CilOperand.MethodInstance(copy)), [Address, Address, CliValueKind.I4]),
            (I(33, CilOperation.Return), []));

        Assert.Equal([
            new MemoryRetyping(new(Frame), null, Write: false, Block: true),
            new MemoryRetyping(new(Frame), null, Write: true, Block: true),
            new MemoryRetyping(new(Second), null, Write: false, Block: true),
            new MemoryRetyping(new(Second), null, Write: true, Block: true),
        ], summary.Retypings);
    }

    // A pointer to a struct local passed where a pointer is taken escapes as anything: its memory is re-typed as a
    // block both ways. One passed by reference as its own type, or a null pointer given a by-reference place, is not.
    [Fact]
    public void AnAddressEscapingAsAPointerIsRetypedAsABlock()
    {
        var pointer = Method("Pointer", 5, true, Void, [VoidPointer]);
        var typed = Method("Typed", 6, true, Void, [CliTypeIdentity.ManagedByReference(Frame)]);
        var summary = Summarize(Method("Escape", 1, true, Void), [Frame, CliTypeIdentity.ManagedByReference(Second)],
            instruction => instruction.Offset switch
            {
                2 => pointer,
                4 => typed,
                _ => null,
            },
            (I(0, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), []),
            (I(1, CilOperation.ConvertNativeUInt), [Address]),
            (I(2, CilOperation.Call, new CilOperand.MethodInstance(pointer)), [NativeInt]),
            (I(3, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), []),
            (I(4, CilOperation.Call, new CilOperand.MethodInstance(typed)), [Address]),
            (I(5, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), []),
            (I(6, CilOperation.ConvertNativeUInt), [CliValueKind.I4]),
            (I(7, CilOperation.StoreLocal, new CilOperand.Index(1)), [NativeInt]),
            (I(8, CilOperation.Return), []));

        Assert.Equal([
            new MemoryRetyping(new(Frame), null, Write: false, Block: true),
            new MemoryRetyping(new(Frame), null, Write: true, Block: true),
        ], summary.Retypings);
        Assert.DoesNotContain(Second, summary.Views);
    }

    // A pointer a join carries points where each predecessor's did: through it a struct's memory is read as another
    // struct, which views both and re-types the memory. An instruction whose effect is not known may use what it is
    // given as anything, and after it the pointer points anywhere.
    [Fact]
    public void APointerAtAJoinPointsWhereEachPredecessorsDid()
    {
        var known = Summarize(Method("Join", 1, true, Void, [Int32]), [Frame, Second], _ => null,
            (I(0, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), []),
            (I(1, CilOperation.ConvertNativeUInt), [Address]),
            (I(2, CilOperation.LoadArgument, new CilOperand.Index(0)), [NativeInt]),
            (I(3, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(7)), [NativeInt, CliValueKind.I4]),
            (I(4, CilOperation.Pop), [NativeInt]),
            (I(5, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), []),
            (I(6, CilOperation.ConvertNativeUInt), [CliValueKind.I4]),
            (I(7, CilOperation.LoadObject, new CilOperand.TypeIdentity(Second)), [NativeInt]),
            (I(8, CilOperation.StoreLocal, new CilOperand.Index(1)), [CliValueKind.ValueType]),
            (I(9, CilOperation.Return), []));
        var unknown = Summarize(Method("Unknown", 1, true, Void, [Int32]), [Frame], _ => null,
            (I(0, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), []),
            (I(1, CilOperation.ConvertNativeUInt), [Address]),
            (I(2, CilOperation.LoadArgument, new CilOperand.Index(0)), [NativeInt]),
            (I(3, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(5)), [NativeInt, CliValueKind.I4]),
            (I(4, CilOperation.Call, new CilOperand.None()), [NativeInt]),
            (I(5, CilOperation.LoadObject, new CilOperand.TypeIdentity(Frame)), [NativeInt]),
            (I(6, CilOperation.Pop), [CliValueKind.ValueType]),
            (I(7, CilOperation.Return), []));

        Assert.Equal([Frame, Second], known.Views);
        Assert.Equal([new MemoryRetyping(new(Frame), Second, Write: false)], known.Retypings);
        Assert.Equal([Frame], unknown.Views);
        Assert.Equal([
            new MemoryRetyping(new(Frame), null, Write: false, Block: true),
            new MemoryRetyping(new(Frame), null, Write: true, Block: true),
        ], unknown.Retypings);
    }

    // Comparing addresses, clearing through one or comparing them with Unsafe uses no memory: views compared or cleared
    // through view nothing.
    [Fact]
    public void ComparesAndClearsUseNoMemory()
    {
        var asBytes = Generic("As", 2, ByteReference, [CliTypeIdentity.ManagedByReference(Frame)], [Frame, Byte]);
        var areSame = Generic("AreSame", 3, Int32, [ByteReference, ByteReference], [Byte]);
        var clear = Method("ClearWithReferences", 4, true, Void, [ByteReference, NativeUnsigned], SpanHelpers);
        var summary = Summarize(Method("Compare", 1, true, Void), [Frame], instruction => instruction.Offset switch
            {
                1 or 3 or 8 => asBytes,
                4 => areSame,
                11 => clear,
                _ => null,
            },
            (I(0, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), []),
            (I(1, CilOperation.Call, new CilOperand.MethodInstance(asBytes)), [Address]),
            (I(2, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), [Address]),
            (I(3, CilOperation.Call, new CilOperand.MethodInstance(asBytes)), [Address, Address]),
            (I(4, CilOperation.Call, new CilOperand.MethodInstance(areSame)), [Address, Address]),
            (I(5, CilOperation.Pop), [CliValueKind.I4]),
            (I(6, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), []),
            (I(7, CilOperation.Duplicate), [Address]),
            (I(8, CilOperation.Call, new CilOperand.MethodInstance(asBytes)), [Address, Address]),
            (I(9, CilOperation.CompareEqual), [Address, Address]),
            (I(10, CilOperation.LoadInt32, new CilOperand.ConstantI4(8)), [CliValueKind.I4]),
            (I(11, CilOperation.Call, new CilOperand.MethodInstance(clear)), [CliValueKind.I4, CliValueKind.I4]),
            (I(12, CilOperation.Return), []));

        Assert.Empty(summary.Views);
        Assert.Empty(summary.Retypings);
    }

    // A struct method called on bytes viewed as the struct (Unsafe.As<byte, Frame>) reads and writes them as the struct.
    [Fact]
    public void AStructMethodsReceiverIsAccessedAsTheStruct()
    {
        var asFrame = Generic("As", 2, CliTypeIdentity.ManagedByReference(Frame), [ByteReference], [Byte, Frame]);
        var touch = Method("Touch", 3, false, Void, [], Frame);
        var summary = Summarize(Method("Receiver", 1, true, Void), [Byte], instruction => instruction.Offset switch
            {
                1 => asFrame,
                2 => touch,
                _ => null,
            },
            (I(0, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), []),
            (I(1, CilOperation.Call, new CilOperand.MethodInstance(asFrame)), [Address]),
            (I(2, CilOperation.Call, new CilOperand.MethodInstance(touch)), [Address]),
            (I(3, CilOperation.Return), []));

        Assert.Equal([Frame], summary.Views);
        Assert.Equal([new MemoryRetyping(new(Byte), Frame, Write: false), new MemoryRetyping(new(Byte), Frame, Write: true)],
            summary.Retypings);
    }

    // The views and moves of MoveCalls: Unsafe.As<Frame, byte> at 3 and 11, SpanHelpers.Memmove at 17, and the address of
    // Unsafe.As<Frame, byte> at 0.
    private static MethodInstanceModel? MoveCalls(CilInstruction instruction) => instruction.Offset switch
    {
        0 or 3 or 11 => Generic("As", 2, ByteReference, [CliTypeIdentity.ManagedByReference(Frame)], [Frame, Byte]),
        17 => Method("Memmove", 3, true, Void, [ByteReference, ByteReference, NativeUnsigned], SpanHelpers),
        _ => null,
    };

    private static MethodInstanceModel Generic(string name, int token, CliTypeIdentity returns, CliTypeIdentity[] parameters,
        CliTypeIdentity[] arguments)
    {
        var signature = new MethodSignatureModel(returns, [.. parameters]);
        return new(new(new(CoreLib, 0x06000000 + token), new(CoreLib, 0x02000001), name, true, signature, arguments.Length),
            Unsafe, [.. arguments], signature);
    }
}
