// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.ReceiverFlow;

// What each address helper does with the memory its arguments point into, by declaring type, name, method arguments
// and parameter shapes; any other method is none of them.
public sealed class AddressCallsTests
{
    private static readonly AssemblyIdentity CoreLib = new(CoreLibrary.Name);
    private static readonly CliTypeIdentity Unsafe = CliTypeIdentity.Named(CoreLib, "System.Runtime.CompilerServices", "Unsafe", false);
    private static readonly CliTypeIdentity SpanHelpers = CliTypeIdentity.Named(CoreLib, "System", "SpanHelpers", false);
    private static readonly CliTypeIdentity Buffer = CliTypeIdentity.Named(CoreLib, "System", "Buffer", false);
    private static readonly CliTypeIdentity Other = CliTypeIdentity.Named(CoreLib, "System", "Other", false);
    private static readonly CliTypeIdentity Frame = CliTypeIdentity.Named(new("Flow"), "Fixtures", "Frame", true);
    private static readonly CliTypeIdentity Second = CliTypeIdentity.Named(new("Flow"), "Fixtures", "Second", true);
    private static readonly CliTypeIdentity Byte = CliTypeIdentity.Primitive("u1", CliValueKind.I4, isValueType: true);
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4, isValueType: true);
    private static readonly CliTypeIdentity NativeUnsigned = CliTypeIdentity.Primitive("nativeuint", CliValueKind.NativeInt, isValueType: true);
    private static readonly CliTypeIdentity Object = CliTypeIdentity.Primitive("object", CliValueKind.ManagedReference, isValueType: false);
    private static readonly CliTypeIdentity Void = CliTypeIdentity.FromStackKind(CliValueKind.Void);
    private static readonly CliTypeIdentity VoidPointer = CliTypeIdentity.UnmanagedPointer(Void);
    private static readonly CliTypeIdentity ByteReference = CliTypeIdentity.ManagedByReference(Byte);
    private static readonly CliTypeIdentity ObjectReference = CliTypeIdentity.ManagedByReference(Object);
    private static readonly CliTypeIdentity FrameReference = CliTypeIdentity.ManagedByReference(Frame);
    private static readonly CliTypeIdentity Generic = CliTypeIdentity.GenericParameter(method: true, 0);
    private static readonly CliTypeIdentity ReadOnlyObject = CliTypeIdentity.Modified(ObjectReference,
        CliTypeIdentity.Named(CoreLib, "System.Runtime.InteropServices", "InAttribute", false), isRequired: true);

    [Fact]
    public void UnsafeAsBetweenAStructAndDataIsAViewAndToAReferenceAViewOfData()
    {
        Assert.Equal(new AddressCall(AddressCallKind.View, Frame), Of(Unsafe, "As", [Frame, Byte], [FrameReference]));
        Assert.Equal(new AddressCall(AddressCallKind.View, Frame), Of(Unsafe, "As", [Byte, Frame], [ByteReference]));
        Assert.Equal(new AddressCall(AddressCallKind.DataView, Object, From: Frame), Of(Unsafe, "As", [Frame, Object], [FrameReference]));
        Assert.Equal(new AddressCall(AddressCallKind.Link), Of(Unsafe, "As", [Frame, Second], [FrameReference]));
        Assert.Equal(new AddressCall(AddressCallKind.Link), Of(Unsafe, "As", [Object, Byte], [ObjectReference]));
        Assert.Equal(new AddressCall(AddressCallKind.Link), Of(Unsafe, "As", [Byte, Generic], [ByteReference]));
        Assert.Equal(new AddressCall(AddressCallKind.Link), Of(Unsafe, "As", [Frame, Generic], [FrameReference]));
        Assert.Equal(AddressCall.None, Of(Unsafe, "As", [Object], [Object]));
    }

    [Fact]
    public void AsRefOfAPointerToAReferenceIsAViewOfDataAndOtherAddressComputationsLink()
    {
        Assert.Equal(new AddressCall(AddressCallKind.DataView, Object), Of(Unsafe, "AsRef", [Object], [VoidPointer]));
        Assert.Equal(new AddressCall(AddressCallKind.Link), Of(Unsafe, "AsRef", [Byte], [VoidPointer]));
        Assert.Equal(new AddressCall(AddressCallKind.Link), Of(Unsafe, "AsRef", [Object], [ReadOnlyObject]));
        Assert.Equal(new AddressCall(AddressCallKind.Link), Of(Unsafe, "AsPointer", [Frame], [FrameReference]));
        Assert.Equal(AddressCall.None, Of(Unsafe, "AsPointer", [Frame], [Int32]));
        foreach (var name in (string[])["Add", "Subtract"])
            Assert.Equal(new AddressCall(AddressCallKind.Offset, Frame), Of(Unsafe, name, [Frame], [FrameReference, NativeUnsigned]));
        foreach (var name in (string[])["AddByteOffset", "SubtractByteOffset"])
            Assert.Equal(new AddressCall(AddressCallKind.Offset), Of(Unsafe, name, [Frame], [FrameReference, NativeUnsigned]));
        Assert.Equal(new AddressCall(AddressCallKind.Offset, Frame), Of(Unsafe, "Add", [Frame], [VoidPointer, Int32]));
        Assert.Equal(AddressCall.None, Of(Unsafe, "Add", [Frame], []));
        Assert.Equal(AddressCall.None, Of(Unsafe, "Add", [Frame], [Int32, Int32]));
        Assert.Equal(AddressCall.None, Of(Unsafe, "AddByteOffset", [Frame], [Int32, Int32]));
    }

    [Fact]
    public void UnsafeReadsWritesMovesClearsAndComparesAreNamedSo()
    {
        Assert.Equal(new AddressCall(AddressCallKind.Read, Frame), Of(Unsafe, "Read", [Frame], [VoidPointer]));
        Assert.Equal(new AddressCall(AddressCallKind.Read, Frame), Of(Unsafe, "ReadUnaligned", [Frame], [ByteReference]));
        Assert.Equal(new AddressCall(AddressCallKind.Write, Frame), Of(Unsafe, "Write", [Frame], [VoidPointer, Frame]));
        Assert.Equal(new AddressCall(AddressCallKind.Write, Frame), Of(Unsafe, "WriteUnaligned", [Frame], [ByteReference, Frame]));
        Assert.Equal(new AddressCall(AddressCallKind.Move), Of(Unsafe, "Copy", [Frame], [VoidPointer, FrameReference]));
        foreach (var name in (string[])["CopyBlock", "CopyBlockUnaligned"])
            Assert.Equal(new AddressCall(AddressCallKind.Move), Of(Unsafe, name, [], [ByteReference, ByteReference, Int32]));
        foreach (var name in (string[])["InitBlock", "InitBlockUnaligned"])
            Assert.Equal(new AddressCall(AddressCallKind.Clear), Of(Unsafe, name, [], [ByteReference, Byte, Int32]));
        // A method instance of a method without type arguments may leave them unset.
        var unset = Method(Unsafe, "CopyBlock", [], [ByteReference, ByteReference, Int32]) with { MethodArguments = default };
        Assert.Equal(new AddressCall(AddressCallKind.Move), AddressCalls.Of(unset));
        Assert.Equal(new AddressCall(AddressCallKind.Clear), Of(Unsafe, "SkipInit", [Frame], [FrameReference]));
        foreach (var name in (string[])["AreSame", "ByteOffset", "IsAddressLessThan", "IsAddressGreaterThan",
            "IsAddressLessThanOrEqualTo", "IsAddressGreaterThanOrEqualTo", "IsNullRef"])
        {
            Assert.Equal(new AddressCall(AddressCallKind.Compare), Of(Unsafe, name, [Frame], [FrameReference, FrameReference]));
        }
        Assert.Equal(AddressCall.None, Of(Unsafe, "SizeOf", [Frame], []));
    }

    // A program's own Unsafe, SpanHelpers or Buffer, such as a polyfill, does whatever it wrote: its calls name no address.
    [Fact]
    public void AProgramsOwnNamesakesNameNoAddress()
    {
        var program = new AssemblyIdentity("Program");
        Assert.Equal(AddressCall.None,
            Of(CliTypeIdentity.Named(program, "System.Runtime.CompilerServices", "Unsafe", false), "Read", [Frame], [VoidPointer]));
        Assert.Equal(AddressCall.None,
            Of(CliTypeIdentity.Named(program, "System", "SpanHelpers", false), "Memmove", [], [ByteReference, ByteReference, NativeUnsigned]));
        Assert.Equal(AddressCall.None,
            Of(CliTypeIdentity.Named(program, "System", "Buffer", false), "Memmove", [], [ByteReference, ByteReference, NativeUnsigned]));
    }

    [Fact]
    public void SpanHelpersAndBufferMovesAndClearsNameTheirAddresses()
    {
        Assert.Equal(new AddressCall(AddressCallKind.Move), Of(SpanHelpers, "Memmove", [], [ByteReference, ByteReference, NativeUnsigned]));
        Assert.Equal(AddressCall.None, Of(SpanHelpers, "Memmove", [], [ByteReference, Int32, NativeUnsigned]));
        Assert.Equal(AddressCall.None, Of(SpanHelpers, "Memmove", [], [Int32, ByteReference, NativeUnsigned]));
        foreach (var name in (string[])["ClearWithReferences", "ClearWithoutReferences"])
            Assert.Equal(new AddressCall(AddressCallKind.Clear), Of(SpanHelpers, name, [], [ByteReference, NativeUnsigned]));
        Assert.Equal(AddressCall.None, Of(SpanHelpers, "ClearWithReferences", [], [Int32, NativeUnsigned]));
        Assert.Equal(AddressCall.None, Of(SpanHelpers, "Fill", [], [ByteReference, NativeUnsigned]));
        foreach (var name in (string[])["Memmove", "BulkMoveWithWriteBarrier", "BulkMoveWithWriteBarrierBatch",
            "BulkMoveWithWriteBarrierInternal"])
        {
            Assert.Equal(new AddressCall(AddressCallKind.Move), Of(Buffer, name, [], [ByteReference, ByteReference, NativeUnsigned]));
        }
        Assert.Equal(AddressCall.None, Of(Buffer, "Memmove", [], [ByteReference, Int32, NativeUnsigned]));
        Assert.Equal(AddressCall.None, Of(Buffer, "Memmove", [], [Int32, ByteReference, NativeUnsigned]));
        Assert.Equal(new AddressCall(AddressCallKind.Move, Destination: 1, Source: 0),
            Of(Buffer, "MemoryCopy", [], [VoidPointer, VoidPointer, Int32, Int32]));
        Assert.Equal(AddressCall.None, Of(Buffer, "MemoryCopy", [], [VoidPointer, Int32, Int32, Int32]));
        Assert.Equal(AddressCall.None, Of(Buffer, "MemoryCopy", [], [Int32, VoidPointer, Int32, Int32]));
        Assert.Equal(new AddressCall(AddressCallKind.Clear), Of(Buffer, "RecordReferenceWrites", [], [ByteReference, NativeUnsigned]));
        Assert.Equal(AddressCall.None, Of(Buffer, "RecordReferenceWrites", [], [Int32, NativeUnsigned]));
        Assert.Equal(AddressCall.None, Of(Buffer, "BlockCopy", [], [Object, Int32, Object, Int32, Int32]));
        Assert.Equal(AddressCall.None, Of(Other, "Memmove", [], [ByteReference, ByteReference, NativeUnsigned]));
    }

    // Only a view is left to its call sites: the engine views every other reached Unsafe method's structs as before.
    [Fact]
    public void OnlyAViewIsViewedPerSite()
    {
        Assert.True(AddressCalls.ViewsPerSite(Method(Unsafe, "As", [Frame, Byte], [FrameReference])));
        Assert.False(AddressCalls.ViewsPerSite(Method(Unsafe, "As", [Frame, Second], [FrameReference])));
    }

    [Fact]
    public void DataIsANumberOrPointerAndAStructIsANamedValueType()
    {
        Assert.True(AddressCalls.IsData(Byte));
        Assert.True(AddressCalls.IsData(VoidPointer));
        Assert.False(AddressCalls.IsData(Frame));
        Assert.False(AddressCalls.IsData(Object));
        Assert.False(AddressCalls.IsData(null));
        Assert.True(AddressCalls.IsStruct(Frame));
        Assert.False(AddressCalls.IsStruct(Byte));
        Assert.False(AddressCalls.IsStruct(Generic));
        Assert.False(AddressCalls.IsStruct(null));
    }

    private static AddressCall Of(CliTypeIdentity declaring, string name, CliTypeIdentity[] arguments, CliTypeIdentity[] parameters) =>
        AddressCalls.Of(Method(declaring, name, arguments, parameters));

    private static MethodInstanceModel Method(CliTypeIdentity declaring, string name, CliTypeIdentity[] arguments,
        CliTypeIdentity[] parameters)
    {
        var signature = new MethodSignatureModel(Void, [.. parameters]);
        return new(new(new(CoreLib, 0x06000001), new(CoreLib, 0x02000001), name, true, signature, arguments.Length),
            declaring, [.. arguments], signature);
    }
}
