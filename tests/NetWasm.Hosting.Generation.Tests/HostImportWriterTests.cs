// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using Xunit;

namespace NetWasm.Hosting.Generation.Tests;

public sealed class HostImportWriterTests
{
    private static readonly HostInteropStatusAbi Status = new(0, 1, 0);
    private static readonly HostInteropTargetLayout Layout = new(4, 4, 8, 4, 8, 0, 4);

    [Fact]
    public void WritesArgumentsInOrder()
    {
        var arguments = Arguments().Write(["i32", "bool", "i52"]);
        Assert.Equal(["a0", "a1", "a2"], arguments.Names);
        ExpressionAssert.Equal("a0, a1 !== 0, safeNumber(a2)", ["interop-safe-number.mjs#safeNumber"], arguments.Values);
        Assert.Throws<InvalidOperationException>(() => Arguments().Write(["callback"]));
    }

    [Fact]
    public void ANullableArgumentIsTwoWasmValues()
    {
        var arguments = Arguments().Write(["i32?", "bool", "bool?"]);
        Assert.Equal(["a0", "a0v", "a1", "a2", "a2v"], arguments.Names);
        ExpressionAssert.Equal("a0 === 0 ? null : a0v, a1 !== 0, a2 === 0 ? null : a2v !== 0", [], arguments.Values);
        Assert.Throws<InvalidOperationException>(() => Arguments().Write(["callback?"]));
    }

    [Theory]
    [InlineData(4, "liftView32")]
    [InlineData(8, "liftView64")]
    public void ASpanArgumentIsAViewOfTheProgramsMemory(int size, string function)
    {
        var arguments = Arguments(size).Write(["f64-view"]);
        Assert.Equal(["a0"], arguments.Names);
        ExpressionAssert.Equal($"{function}(host, <a0>, 4, 0, Float64Array)", [$"host-value-lifting.mjs#{function}"], arguments.Values);
    }

    [Fact]
    public void ADirectImportReturnsItsValueAndThrows() =>
        ExpressionAssert.Equal(
            "(p) => { try { return low(f(args)); } catch (error) { host.errors.captureThrow(error); throw error; } }",
            ["m#lift", "m#low"], Direct("i32").Write(Import("i32", JavaScriptDirectImport.DirectCall), "f"));

    [Fact]
    public void ADirectVoidImportReturnsNothing() =>
        ExpressionAssert.Equal(
            "(p) => { try { f(args); } catch (error) { host.errors.captureThrow(error); throw error; } }",
            ["m#lift"], Direct("i32").Write(Import("void", JavaScriptDirectImport.DirectCall), "f"));

    [Fact]
    public void AStatusImportStoresItsResultAndReturnsTheStatus() =>
        ExpressionAssert.Equal(
            "(p, result) => { try { writeI32(host, <result>, low(f(args))); return 0; } catch (error) { host.errors.captureThrow(error); return 1; } }",
            ["m#lift", "host-result-writing.mjs#writeI32", "m#low"], ByStatus().Write(Import("i32"), "f"));

    [Theory]
    [InlineData(0, "<result>")]
    [InlineData(8, "(<result>) + 8")]
    public void AResultIsStoredAtTheContractsOffset(int offset, string address) =>
        Assert.Equal(address, new ResultHostAddressWriter(new MarkedAddress(), Status with { ScalarResultOffset = offset }).Write("result"));

    [Fact]
    public void AStatusLineReturnsTheContractsStatuses() =>
        Assert.Equal("(a, b) => { try { run(); return 3; } catch (error) { host.errors.captureThrow(error); return 4; } }",
            new HostStatusLineWriter(new(3, 4, 0)).Write(["a", "b"], "run()"));

    [Fact]
    public void AVoidStatusImportStoresNothing() =>
        ExpressionAssert.Equal(
            "(p, result) => { try { f(args); return 0; } catch (error) { host.errors.captureThrow(error); return 1; } }",
            ["m#lift"], ByStatus().Write(Import("void"), "f"));

    [Fact]
    public void AnAsyncImportStartsTheTasksCompletion() =>
        ExpressionAssert.Equal(
            "(p, task) => { try { startAsyncImport(host, task, f(args), { resolve: \"yes\", reject: \"no\", cancel: \"stop\" }, settle); return 0; } catch (error) { host.errors.captureThrow(error); return 1; } }",
            ["host-async-import.mjs#startAsyncImport", "m#lift", "m#settle"], Async().Write(AsyncImport, "f"));

    [Theory]
    [InlineData("void", 4, "settleVoid", "host-async-import.mjs#settleVoid")]
    [InlineData("string", 4, "settleHandle(checkString)", "host-async-import.mjs#settleHandle", "host-value-checking.mjs#checkString")]
    [InlineData("any", 4, "settleHandle(checkAny)", "host-async-import.mjs#settleHandle", "host-value-checking.mjs#checkAny")]
    [InlineData("object", 4, "settleObject", "host-async-import.mjs#settleObject")]
    [InlineData("bytes", 4, "settleArray32(toNumbers, Uint8Array)", "host-async-import.mjs#settleArray32", "host-number-arrays.mjs#toNumbers")]
    [InlineData("i64[]", 8, "settleArray64(toBigIntegers, BigInt64Array)", "host-async-import.mjs#settleArray64", "host-number-arrays.mjs#toBigIntegers")]
    [InlineData("date?", 4, "settleNullable(lowerDate)", "host-async-import.mjs#settleNullable", "interop-scalar-lowering.mjs#lowerDate")]
    [InlineData("i32", 4, "settleScalar(lowerI32)", "host-async-import.mjs#settleScalar", "interop-scalar-lowering.mjs#lowerI32")]
    public void WritesATypesSettling(string type, int size, string code, params string[] helpers) =>
        ExpressionAssert.Equal(code, helpers, Settling(size).Write(type));

    [Fact]
    public void AnAsyncImportNeedsItsExportsAndAKnownResult()
    {
        Assert.Null(Settling(4).Write("callback"));
        Assert.Null(Settling(4).Write("callback?"));
        Assert.Throws<InvalidOperationException>(() => Async().Write(AsyncImport with { RejectExport = null }, "f"));
        Assert.Throws<InvalidOperationException>(() => Async().Write(AsyncImport with { Result = "callback" }, "f"));
    }

    [Fact]
    public void EachLeavesTheOthersImports()
    {
        Assert.Null(Async().Write(Import("i32"), "f"));
        Assert.Null(Direct("i32").Write(Import("i32"), "f"));
        Assert.Null(ByStatus().Write(Import("i32", JavaScriptDirectImport.DirectCall), "f"));
        Assert.Null(ByStatus().Write(Import("i32") with { AsyncReturn = "task" }, "f"));
    }

    [Fact]
    public void AResultNoneTakesIsAnError()
    {
        Assert.Throws<InvalidOperationException>(() => Direct("i32").Write(Import("f64", JavaScriptDirectImport.DirectCall), "f"));
        Assert.Throws<InvalidOperationException>(() => ByStatus().Write(Import("f64"), "f"));
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        var arguments = new FixedArguments();
        var results = new ScalarHostResultWriter(new FixedLowerer("i32"), new ScalarHostStoreFinder());
        Assert.Throws<ArgumentNullException>(() => new HostArgumentWriter(null!));
        Assert.Throws<ArgumentNullException>(() => new DirectHostImportWriter(null!, new FixedLowerer("i32")));
        Assert.Throws<ArgumentNullException>(() => new DirectHostImportWriter(arguments, null!));
        Assert.Throws<ArgumentNullException>(() => Direct("i32").Write(null!, "f"));
        Assert.Throws<ArgumentNullException>(() => new StatusHostImportWriter(null!, results, new MarkedAddress(), Lines));
        Assert.Throws<ArgumentNullException>(() => new StatusHostImportWriter(arguments, null!, new MarkedAddress(), Lines));
        Assert.Throws<ArgumentNullException>(() => new StatusHostImportWriter(arguments, results, null!, Lines));
        Assert.Throws<ArgumentNullException>(() => new StatusHostImportWriter(arguments, results, new MarkedAddress(), null!));
        Assert.Throws<ArgumentNullException>(() => ByStatus().Write(null!, "f"));
        Assert.Throws<ArgumentNullException>(() => new AsyncHostImportWriter(null!, new FixedSettling(), Lines));
        Assert.Throws<ArgumentNullException>(() => new AsyncHostImportWriter(arguments, null!, Lines));
        Assert.Throws<ArgumentNullException>(() => new AsyncHostImportWriter(arguments, new FixedSettling(), null!));
        Assert.Throws<ArgumentNullException>(() => Async().Write(null!, "f"));
        Assert.Throws<ArgumentNullException>(() => new HostStatusLineWriter(null!));
        Assert.Throws<ArgumentNullException>(() => new ResultHostAddressWriter(null!, Status));
        Assert.Throws<ArgumentNullException>(() => new ResultHostAddressWriter(new MarkedAddress(), null!));
        Assert.Throws<ArgumentNullException>(() => new ScalarHostSettlingWriter(null!));
        Assert.Throws<ArgumentNullException>(() => new NullableHostSettlingWriter(null!));
        Assert.Throws<ArgumentNullException>(() => new HandleHostSettlingWriter(null!));
        Assert.Throws<ArgumentNullException>(() => new NumberArrayHostSettlingWriter(null!, Layout));
        Assert.Throws<ArgumentNullException>(() => new NumberArrayHostSettlingWriter(HostNumberArrays.All, null!));
        Assert.Throws<ArgumentNullException>(() => new CompositeHostSettlingWriter(null!));
        Assert.Throws<ArgumentNullException>(() => new ValueHostArgumentLifter(null!));
        Assert.Throws<ArgumentNullException>(() => new NullableHostArgumentLifter(null!));
        Assert.Throws<ArgumentNullException>(() => new MemoryViewHostArgumentLifter(null!, new MarkedAddress(), Layout));
        Assert.Throws<ArgumentNullException>(() => new MemoryViewHostArgumentLifter(HostMemoryViews.All, null!, Layout));
        Assert.Throws<ArgumentNullException>(() => new MemoryViewHostArgumentLifter(HostMemoryViews.All, new MarkedAddress(), null!));
        Assert.Throws<ArgumentNullException>(() => new CompositeHostArgumentLifter(null!));
    }

    private static HostInteropImport AsyncImport => Import("i32") with
    {
        AsyncReturn = "task",
        ResolveExport = "yes",
        RejectExport = "no",
        CancelExport = "stop",
    };

    private static AsyncHostImportWriter Async() => new(new FixedArguments(), new FixedSettling(), Lines);

    private static CompositeHostSettlingWriter Settling(int size)
    {
        var lowerers = new ScalarHostFunctionLowerer();
        return new([new VoidHostSettlingWriter(), new ScalarHostSettlingWriter(lowerers), new NullableHostSettlingWriter(lowerers),
            new HandleHostSettlingWriter(HostHandleTypes.Passing), new ObjectHostSettlingWriter(),
            new NumberArrayHostSettlingWriter(HostNumberArrays.All, Layout with { ManagedReferenceSize = size })]);
    }

    private static HostArgumentWriter Arguments(int size = 4)
    {
        var scalars = new ScalarHostValueLifter();
        return new(new CompositeHostArgumentLifter([new ValueHostArgumentLifter(scalars), new NullableHostArgumentLifter(scalars),
            new MemoryViewHostArgumentLifter(HostMemoryViews.All, new MarkedAddress(), Layout with { ManagedReferenceSize = size })]));
    }

    private static HostInteropImport Import(string result, string call = JavaScriptDirectImport.StatusCall) =>
        new("module", "name", ["i32"], result) { Call = call };

    private static DirectHostImportWriter Direct(string result) => new(new FixedArguments(), new FixedLowerer(result));

    private static StatusHostImportWriter ByStatus() =>
        new(new FixedArguments(), new ScalarHostResultWriter(new FixedLowerer("i32"), new ScalarHostStoreFinder()), new MarkedAddress(), Lines);

    private static HostStatusLineWriter Lines => new(Status);

    private sealed class FixedSettling : IHostSettlingWriter
    {
        public HostExpression? Write(string type) => type == "i32" ? new("settle", [new("m", "settle")]) : null;
    }

    private sealed class FixedArguments : IHostArgumentWriter
    {
        public HostArguments Write(ImmutableArray<string> types) => new(["p"], new("args", [new("m", "lift")]));
    }
}
