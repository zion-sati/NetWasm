// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using Xunit;

namespace NetWasm.Hosting.Generation.Tests;

public sealed class ReferenceHostValueLifterTests
{
    private static readonly HostInteropTargetLayout Layout = new(4, 5, 9, 6, 10, 0, 4);

    [Fact]
    public void WritesAnAddressForEachTarget()
    {
        Assert.Equal("v >>> 0", new Wasm32HostAddressWriter().Write("v"));
        Assert.Equal("Number(v)", new Wasm64HostAddressWriter().Write("v"));
    }

    [Fact]
    public void LiftsAStringAtTheLayoutsOffsets()
    {
        var lifter = new StringHostValueLifter(new MarkedAddress(), Layout);
        ExpressionAssert.Equal("liftString(host, <v>, 5, 9)", ["host-value-lifting.mjs#liftString"], lifter.Lift("string", "v"));
        Assert.Null(lifter.Lift("object", "v"));
    }

    [Theory]
    [InlineData("bytes", 4, "liftArray32", "Uint8Array")]
    [InlineData("i64[]", 8, "liftArray64", "BigInt64Array")]
    public void LiftsANumberArrayAtTheProgramsPointerSize(string type, int size, string function, string constructor)
    {
        var lifter = new NumberArrayHostValueLifter(HostNumberArrays.All, new MarkedAddress(), Layout with { ManagedReferenceSize = size });
        ExpressionAssert.Equal($"{function}(host, <v>, 6, 10, {constructor})", [$"host-value-lifting.mjs#{function}"], lifter.Lift(type, "v"));
        Assert.Null(lifter.Lift("string", "v"));
    }

    [Theory]
    [InlineData("any")]
    [InlineData("error")]
    [InlineData("any[]")]
    [InlineData("string[]")]
    [InlineData("object[]")]
    [InlineData("memory-view")]
    public void TakesAValueTheProgramMade(string type)
    {
        var lifter = new GivenHostValueLifter();
        ExpressionAssert.Equal("takeHandle(host, v)", ["host-value-lifting.mjs#takeHandle"], lifter.Lift(type, "v"));
        Assert.Null(lifter.Lift("object", "v"));
    }

    [Theory]
    [InlineData("bool", "readBool")]
    [InlineData("i8", "readI8")]
    [InlineData("u8", "readU8")]
    [InlineData("char", "readChar")]
    [InlineData("i16", "readI16")]
    [InlineData("u16", "readU16")]
    [InlineData("i32", "readI32")]
    [InlineData("u32", "readU32")]
    [InlineData("i64", "readI64")]
    [InlineData("u64", "readU64")]
    [InlineData("i52", "readI52")]
    [InlineData("f32", "readF32")]
    [InlineData("f64", "readF64")]
    [InlineData("date", "readDate")]
    public void LiftsAReturnedNullableFromItsRecord(string type, string reader)
    {
        var lifter = new NullableHostValueLifter(new ScalarHostReaderFinder(), new MarkedAddress());
        ExpressionAssert.Equal($"liftNullable(host, <v>, {reader})",
            ["host-value-lifting.mjs#liftNullable", $"host-value-reading.mjs#{reader}"], lifter.Lift(type + "?", "v"));
        Assert.Null(lifter.Lift(type, "v"));
        Assert.Null(lifter.Lift("string?", "v"));
    }

    [Fact]
    public void LiftsAnObjectByItsHandle()
    {
        var lifter = new ObjectHostValueLifter();
        ExpressionAssert.Equal("liftObject(host, v)", ["host-value-lifting.mjs#liftObject"], lifter.Lift("object", "v"));
        Assert.Equal("liftObject(host, v)", lifter.Lift("subscription", "v")?.Code);
        Assert.Null(lifter.Lift("string", "v"));
    }

    [Fact]
    public void ACompositeUsesTheFirstLifterThatTakesTheType()
    {
        var lifter = new CompositeHostValueLifter([new FixedLifter("a", "first"), new FixedLifter("a", "second"), new FixedLifter("b", "third")]);
        Assert.Equal("first(v)", lifter.Lift("a", "v")?.Code);
        Assert.Equal("third(v)", lifter.Lift("b", "v")?.Code);
        Assert.Null(lifter.Lift("c", "v"));
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new StringHostValueLifter(null!, Layout));
        Assert.Throws<ArgumentNullException>(() => new StringHostValueLifter(new MarkedAddress(), null!));
        Assert.Throws<ArgumentNullException>(() => new NumberArrayHostValueLifter(null!, new MarkedAddress(), Layout));
        Assert.Throws<ArgumentNullException>(() => new NumberArrayHostValueLifter(HostNumberArrays.All, null!, Layout));
        Assert.Throws<ArgumentNullException>(() => new NumberArrayHostValueLifter(HostNumberArrays.All, new MarkedAddress(), null!));
        Assert.Throws<ArgumentNullException>(() => new NullableHostValueLifter(null!, new MarkedAddress()));
        Assert.Throws<ArgumentNullException>(() => new NullableHostValueLifter(new ScalarHostReaderFinder(), null!));
        Assert.Throws<ArgumentNullException>(() => new CompositeHostValueLifter(null!));
    }

    private sealed class FixedLifter(string takes, string function) : IHostValueLifter
    {
        public HostExpression? Lift(string type, string value) => type == takes ? new($"{function}({value})") : null;
    }
}
