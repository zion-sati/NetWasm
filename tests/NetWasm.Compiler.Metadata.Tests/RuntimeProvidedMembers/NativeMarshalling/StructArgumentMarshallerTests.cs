// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeProvidedMembers.NativeMarshalling;

using static CilBodyElements;

public sealed class StructArgumentMarshallerTests
{
    private static readonly CliTypeIdentity NativeInt = CliTypeIdentity.FromStackKind(CliValueKind.NativeInt);
    private static readonly CliTypeIdentity Pointer = CliTypeIdentity.UnmanagedPointer(CliTypeIdentity.FromStackKind(CliValueKind.Void));

    private static NativeArgumentStreams Plan(CliTypeIdentity native, bool byReference, bool isIn, bool isOut, bool strings = false) =>
        StructArgumentMarshaller.Plan(1, new Copier(strings), native, byReference, isIn, isOut);

    // The caller's delegates live until the call is over, and a by-reference struct's before native code's replace them.
    [Theory]
    [InlineData(false, true, false, "Pop")]
    [InlineData(true, true, false, "Pop")]
    [InlineData(true, true, true, "Pop Return")]
    [InlineData(true, false, true, "Return")]
    public void WhatWentInIsKeptAliveBeforeTheCopyComesBack(bool byReference, bool isIn, bool isOut, string after)
    {
        var streams = Plan(NativeInt, byReference, isIn, isOut);

        Assert.Equal(after, string.Join(' ', ConversionStubs.Lines(streams, streams.Unmarshal)));
        Assert.Equal(isIn, ConversionStubs.Lines(streams, streams.Marshal).Contains("Throw"));
    }

    // Native code takes the copy's address, or its one scalar, which a pointer is too.
    [Fact]
    public void ACopyGoesByItsAddressOrItsScalar()
    {
        var address = Plan(NativeInt, byReference: false, isIn: true, isOut: false);
        var scalar = Plan(Pointer, byReference: false, isIn: true, isOut: false);

        Assert.Equal(["LoadLocal 0"], ConversionStubs.Lines(address, address.Load));
        Assert.Equal(["LoadLocal 0", $"LoadObject {Pointer.CanonicalName}"], ConversionStubs.Lines(scalar, scalar.Load));
    }

    // Freed in the finally, unless an earlier argument kept the copy from being made, so it starts zeroed.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ItsStringsAreFreedOnceTheCallIsOver(bool isIn)
    {
        var streams = Plan(NativeInt, byReference: true, isIn, isOut: true, strings: true);

        Assert.Equal(["LoadLocal 0", "BranchIfFalse L0", "LoadLocal 0", "Break", "L0:"], ConversionStubs.Lines(streams, streams.Cleanup));
        Assert.Contains("InitializeBlock", ConversionStubs.Lines(streams, streams.Marshal));
        Assert.Single(streams.Locals);
        Assert.Empty(Plan(NativeInt, byReference: true, isIn, isOut: true).Cleanup);
    }

    // By value a function owns the memory it gets and may move the pointers in it; a pointer passed alone is a copy already.
    [Fact]
    public void AFunctionThatTakesTheStructByValueGetsASecondCopy()
    {
        var address = Plan(NativeInt, byReference: false, isIn: true, isOut: false, strings: true);
        var scalar = Plan(Pointer, byReference: false, isIn: true, isOut: false, strings: true);

        Assert.Equal(["LoadLocal 1"], ConversionStubs.Lines(address, address.Load));
        Assert.Equal(["LoadLocal 1", "LoadLocal 0", "LoadInt32 16", "CopyBlock"], ConversionStubs.Lines(address, address.Marshal)[^4..]);
        Assert.Equal(["LoadLocal 0", "BranchIfFalse L0", "LoadLocal 0", "Break", "L0:"], ConversionStubs.Lines(address, address.Cleanup));
        Assert.Equal(["LoadLocal 0", $"LoadObject {Pointer.CanonicalName}"], ConversionStubs.Lines(scalar, scalar.Load));
        Assert.Single(scalar.Locals);
    }

    // Marks its direction, Throw to native and Return to managed, and Pop for what it keeps alive.
    private sealed class Copier(bool strings) : INativeStructCopier, INativeStructDelegateKeeper, INativeStructStringFreer
    {
        public int NativeSize => 16;

        public ImmutableArray<CilBodyElement> LoadSize => [];

        public ImmutableArray<CilBodyElement> Copy(ImmutableArray<CilBodyElement> managed, CilBodyLocal buffer, NativeCopyDirection direction) =>
            [Op(direction == NativeCopyDirection.ToNative ? CilOperation.Throw : CilOperation.Return)];

        public INativeStructDelegateKeeper Delegates => this;

        public ImmutableArray<CilBodyElement> KeepAlive(ImmutableArray<CilBodyElement> managed) => [Op(CilOperation.Pop)];

        public INativeStructStringFreer Strings => this;

        public ImmutableArray<CilBodyElement> Free(CilBodyLocal buffer) => strings ? [Load(buffer), Op(CilOperation.Break)] : [];
    }
}
