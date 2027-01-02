// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeProvidedMembers.NativeMarshalling;

using static CilBodyElements;

// An array of converting structs passes a zeroed native copy, each element copied by its struct's copier in a loop over
// the array, forward by the native size; a null array passes null and nothing is copied.
public sealed class StructArrayArgumentMarshallerTests
{
    private static readonly CliTypeIdentity Flagged = CliTypeIdentity.Named(new("Native"), "Native", "Flagged", isValueType: true);

    [Fact]
    public void AnArrayGoesInAndComesOutElementByElement()
    {
        var streams = Plan(isIn: true, isOut: true);
        string[] Loop(string copy) =>
        [
            "LoadLocal 0", "BranchIfFalse L0", "LoadLocal 0", "StoreLocal 1", "LoadInt32 0", "StoreLocal 2", "Branch L1",
            "L2:", "LoadArgument 1", "LoadLocal 2", $"LoadArrayElementAddress {Flagged.CanonicalName}", "StoreLocal 3",
            "LoadLocal 3", "LoadLocal 1", copy,
            "LoadLocal 1", "LoadInt32 16", "Add", "StoreLocal 1", "LoadLocal 2", "LoadInt32 1", "Add", "StoreLocal 2",
            "L1:", "LoadLocal 2", "LoadArgument 1", "LoadArrayLength", "ConvertInt32", "BranchIfLessThanSigned L2", "L0:",
        ];

        Assert.Equal(["LoadArgument 1", "LoadInt32 16", "ConvertNativeUInt", "AllocateSpaceForUnmanagedElements", "StoreLocal 0",
            .. Loop("Throw")], ConversionStubs.Lines(streams, streams.Marshal));
        Assert.Equal(["LoadLocal 0"], ConversionStubs.Lines(streams, streams.Load));
        Assert.Equal(Loop("Return"), ConversionStubs.Lines(streams, streams.Unmarshal));
        Assert.Equal(["LoadLocal 0", "FreeCoTaskMem"], ConversionStubs.Lines(streams, streams.Cleanup));
    }

    // One that goes neither way only has its memory, and needs no locals of the loop.
    [Theory]
    [InlineData(true, false, 4)]
    [InlineData(false, true, 4)]
    [InlineData(false, false, 1)]
    public void AnArrayIsCopiedOnlyTheWaysItGoes(bool isIn, bool isOut, int locals)
    {
        var streams = Plan(isIn, isOut);

        Assert.Equal((isIn, isOut, locals), (streams.Marshal.Length > 5, !streams.Unmarshal.IsEmpty, streams.Locals.Length));
    }

    // Structs with delegates live until the call is over, in the array they are in.
    [Fact]
    public void AnArrayThatHoldsDelegatesOutlivesTheCall()
    {
        var streams = Plan(isIn: true, isOut: false, delegates: true);

        Assert.Equal(["LoadArgument 1", "KeepAlive"], ConversionStubs.Lines(streams, streams.Unmarshal));
        Assert.DoesNotContain("KeepAlive", ConversionStubs.Lines(streams, Plan(isIn: false, isOut: true, delegates: true).Unmarshal));
    }

    // Every element's, before the memory they are in; an array that goes neither way has none.
    [Fact]
    public void ItsElementsStringsAreFreedWithIt()
    {
        var streams = Plan(isIn: true, isOut: false, strings: true);

        Assert.Equal(["LoadLocal 0", "BranchIfFalse L0", "LoadLocal 0", "StoreLocal 1", "LoadInt32 0", "StoreLocal 2", "Branch L1",
            "L2:", "LoadLocal 1", "Break",
            "LoadLocal 1", "LoadInt32 16", "Add", "StoreLocal 1", "LoadLocal 2", "LoadInt32 1", "Add", "StoreLocal 2",
            "L1:", "LoadLocal 2", "LoadArgument 1", "LoadArrayLength", "ConvertInt32", "BranchIfLessThanSigned L2", "L0:",
            "LoadLocal 0", "FreeCoTaskMem"], ConversionStubs.Lines(streams, streams.Cleanup));
        var neither = Plan(isIn: false, isOut: false, strings: true);
        Assert.Equal(["LoadLocal 0", "FreeCoTaskMem"], ConversionStubs.Lines(neither, neither.Cleanup));
    }

    private static NativeArgumentStreams Plan(bool isIn, bool isOut, bool delegates = false, bool strings = false) =>
        StructArrayArgumentMarshaller.Plan(1, Flagged, new Copier(delegates, strings), isIn, isOut, ConversionStubs.Members());

    // Writes its operands and a mark of its direction: Throw to native, Return to managed.
    private sealed class Copier(bool delegates, bool strings) : INativeStructCopier, INativeStructDelegateKeeper, INativeStructStringFreer
    {
        public int NativeSize => 16;

        public ImmutableArray<CilBodyElement> LoadSize => [Op(CilOperation.LoadInt32, new CilOperand.ConstantI4(16))];

        public ImmutableArray<CilBodyElement> Copy(ImmutableArray<CilBodyElement> managed, CilBodyLocal buffer,
            NativeCopyDirection direction) =>
            [.. managed, Load(buffer), Op(direction == NativeCopyDirection.ToNative ? CilOperation.Throw : CilOperation.Return)];

        public INativeStructDelegateKeeper Delegates => this;

        public ImmutableArray<CilBodyElement> KeepAlive(ImmutableArray<CilBodyElement> managed) => delegates ? [Op(CilOperation.Pop)] : [];

        public INativeStructStringFreer Strings => this;

        public ImmutableArray<CilBodyElement> Free(CilBodyLocal buffer) => strings ? [Load(buffer), Op(CilOperation.Break)] : [];
    }
}
