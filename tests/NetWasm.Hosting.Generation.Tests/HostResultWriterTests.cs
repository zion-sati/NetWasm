// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using Xunit;

namespace NetWasm.Hosting.Generation.Tests;

public sealed class HostResultWriterTests
{
    private static readonly HostInteropTargetLayout Layout = new(4, 4, 8, 4, 8, 0, 4);

    [Theory]
    [InlineData("bool", "writeI32")]
    [InlineData("u32", "writeI32")]
    [InlineData("i64", "writeI64")]
    [InlineData("u64", "writeI64")]
    [InlineData("i52", "writeI64")]
    [InlineData("f32", "writeF32")]
    [InlineData("f64", "writeF64")]
    [InlineData("date", "writeF64")]
    public void StoresAScalarAtItsWidth(string type, string function) =>
        ExpressionAssert.Equal($"{function}(host, at, low(v))", [$"host-result-writing.mjs#{function}", "m#low"],
            new ScalarHostResultWriter(new FixedLowerer(type), new ScalarHostStoreFinder()).Write(type, "at", "v"));

    [Theory]
    [InlineData("string", "checkString")]
    [InlineData("object", "checkObject")]
    [InlineData("any[]", "checkArray")]
    public void StoresACheckedValueAsAHandle(string type, string check) =>
        ExpressionAssert.Equal($"writeHandle(host, at, {check}(v))",
            ["host-result-writing.mjs#writeHandle", $"host-value-checking.mjs#{check}"],
            new HandleHostResultWriter(HostHandleTypes.All).Write(type, "at", "v"));

    [Theory]
    [InlineData("bytes", 4, "writeArray32", "toNumbers", "Uint8Array")]
    [InlineData("i64[]", 8, "writeArray64", "toBigIntegers", "BigInt64Array")]
    public void StoresANumberArrayAsABlock(string type, int size, string write, string convert, string constructor) =>
        ExpressionAssert.Equal($"{write}(host, at, {convert}(v, {constructor}))",
            [$"host-result-writing.mjs#{write}", $"host-number-arrays.mjs#{convert}"],
            new NumberArrayHostResultWriter(HostNumberArrays.All, Layout with { ManagedReferenceSize = size }).Write(type, "at", "v"));

    [Fact]
    public void StoresANullablesFlagAndValue()
    {
        var writer = new NullableHostResultWriter(new FixedFinder("i32", "low"), new FixedFinder("i32", "store"));
        ExpressionAssert.Equal("writeNullable(host, at, v, store, low)", ["host-result-writing.mjs#writeNullable", "m#store", "m#low"],
            writer.Write("i32?", "at", "v"));
        Assert.Null(writer.Write("f64?", "at", "v"));
        Assert.Null(new NullableHostResultWriter(new FixedFinder("i32", "low"), new FixedFinder("f64", "store")).Write("i32?", "at", "v"));
    }

    [Fact]
    public void LeavesOtherTypesToOthers()
    {
        var stores = new ScalarHostStoreFinder();
        IHostResultWriter[] writers = [new ScalarHostResultWriter(new FixedLowerer("odd"), stores), new HandleHostResultWriter(HostHandleTypes.All),
            new NumberArrayHostResultWriter(HostNumberArrays.All, Layout), new NullableHostResultWriter(new ScalarHostFunctionLowerer(), stores)];
        Assert.All(writers, writer => Assert.Null(writer.Write("odd", "at", "v")));
        Assert.All(writers, writer => Assert.Null(writer.Write("callback", "at", "v")));
    }

    [Fact]
    public void ACompositeUsesTheFirstWriterThatTakesTheType()
    {
        var writer = new CompositeHostResultWriter([new ScalarHostResultWriter(new FixedLowerer("i32"), new ScalarHostStoreFinder()), new HandleHostResultWriter(HostHandleTypes.All)]);
        Assert.Equal("writeI32(host, at, low(v))", writer.Write("i32", "at", "v")?.Code);
        Assert.Equal("writeHandle(host, at, checkString(v))", writer.Write("string", "at", "v")?.Code);
        Assert.Null(writer.Write("callback", "at", "v"));
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        var finder = new ScalarHostStoreFinder();
        Assert.Throws<ArgumentNullException>(() => new ScalarHostResultWriter(null!, finder));
        Assert.Throws<ArgumentNullException>(() => new ScalarHostResultWriter(new FixedLowerer("i32"), null!));
        Assert.Throws<ArgumentNullException>(() => new HandleHostResultWriter(null!));
        Assert.Throws<ArgumentNullException>(() => new NumberArrayHostResultWriter(null!, Layout));
        Assert.Throws<ArgumentNullException>(() => new NumberArrayHostResultWriter(HostNumberArrays.All, null!));
        Assert.Throws<ArgumentNullException>(() => new NullableHostResultWriter(null!, finder));
        Assert.Throws<ArgumentNullException>(() => new NullableHostResultWriter(finder, null!));
        Assert.Throws<ArgumentNullException>(() => new CompositeHostResultWriter(null!));
    }
}
