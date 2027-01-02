// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.ByRefVersioning;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.ByRefVersioning.ByRefFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Loops.ByRefVersioning;

public sealed class ByRefReadFinderTests
{
    private const CilOperation Ldarg = CilOperation.LoadArgument;
    private const CilOperation Ldloc = CilOperation.LoadLocal;
    private const CilOperation Stloc = CilOperation.StoreLocal;
    private const CilOperation Ldc = CilOperation.LoadInt32;

    private static readonly CilInstruction Load = new(0, 1, CilOperation.LoadObject, new CilOperand.TypeIdentity(Integer));

    [Fact]
    public void ReadsTheCounterAloneAndOffsetByAConstant()
    {
        Assert.Equal([new(5, 7, null, 0)], Find([I(Ldarg, 0), I(Ldloc, 0), Call(Add)]));
        Assert.Equal([new(5, 9, null, 2)], Find([I(Ldarg, 0), I(Ldloc, 0), I(Ldc, 2), I(CilOperation.Add), Call(Add)]));
        Assert.Equal([new(5, 9, null, -2)], Find([I(Ldarg, 0), I(Ldloc, 0), I(Ldc, 2), I(CilOperation.Subtract), Call(Add)]));
        Assert.Equal([new(5, 8, 7, 0)], Find([I(Ldarg, 0), I(Ldloc, 0), I(CilOperation.ConvertNativeUInt), Call(AddNative)]));
        Assert.Equal([new(5, 10, null, 1)], Find(
            [I(Ldarg, 0), I(Ldloc, 0), I(Ldc, 1), I(CilOperation.ConvertNativeInt), I(CilOperation.Add), Call(AddNative)],
            locals: [CliValueKind.NativeInt, CliValueKind.I4]));
        Assert.Equal([new(5, 7, null, 0)], Find([I(Ldloc, 2), I(Ldloc, 0), Call(Add)],
            locals: [CliValueKind.I4, CliValueKind.I4, CliValueKind.ManagedAddress]));
    }

    // Elements at constant indices ride along with the counter's reads; a loop that reads only them keeps its checks.
    [Fact]
    public void ReadsConstantIndicesOnlyBesideTheCounters()
    {
        Assert.Equal([new(5, 7, null, 0), new(9, 11, null, 5, true)],
            Find([I(Ldarg, 0), I(Ldloc, 0), Call(Add), Load, I(Ldarg, 0), I(Ldc, 5), Call(Add)]));
        Assert.Equal([new(7, 9, null, 0), new(11, 13, null, 3, true)],
            Find([I(Ldc, 3), I(Stloc, 2), I(Ldarg, 0), I(Ldloc, 0), Call(Add), Load, I(Ldarg, 0), I(Ldloc, 2), Call(Add)],
                locals: [CliValueKind.I4, CliValueKind.I4, CliValueKind.I4]));
        Assert.Empty(Find([I(Ldarg, 0), I(Ldc, 5), Call(Add)]));
    }

    [Fact]
    public void ReadsThroughACopyOfTheCounter() => Assert.Equal([new(9, 11, null, 1)], Find(
        [I(Ldloc, 0), I(Ldc, 1), I(CilOperation.Add), I(Stloc, 2), I(Ldarg, 0), I(Ldloc, 2), Call(Add)],
        locals: [CliValueKind.I4, CliValueKind.I4, CliValueKind.I4]));

    // A local that is no one copy of the counter or one constant, stored once in the loop, names no element.
    [Theory]
    [InlineData("bypassed")]
    [InlineData("stored twice")]
    [InlineData("addressed")]
    [InlineData("of another kind")]
    [InlineData("stored outside the reads")]
    [InlineData("a target inside its value")]
    public void RefusesAnIndexLocalItCannotTrace(string shape)
    {
        CilInstruction[] read = [I(Ldloc, 0), I(Ldc, 1), I(CilOperation.Add), I(Stloc, 2), I(Ldarg, 0), I(Ldloc, 2), Call(Add)];
        if (shape == "bypassed") read = [I(Ldloc, 0), Jump(CilOperation.BranchIfTrue, 11), .. read];
        if (shape == "stored outside the reads") read = [I(Ldarg, 0), I(Ldloc, 2), Call(Add)];
        var kinds = shape == "of another kind" ? CliValueKind.NativeInt : CliValueKind.I4;

        Assert.Empty(Find(read,
            locals: [CliValueKind.I4, CliValueKind.I4, kinds],
            stores: shape is "stored twice" ? [(false, 2)] : shape == "stored outside the reads" ? [(false, 2)] : [],
            addressed: shape == "addressed" ? [(false, 2)] : [],
            targets: shape == "a target inside its value" ? [7] : []));
    }

    [Theory]
    [InlineData("a pointer source")]
    [InlineData("a target after the call")]
    [InlineData("a written reference")]
    [InlineData("an addressed reference")]
    [InlineData("an integer argument")]
    [InlineData("an integer local")]
    [InlineData("a target inside the address")]
    [InlineData("an offset of another width")]
    [InlineData("a product")]
    [InlineData("another local")]
    [InlineData("a sum of locals")]
    public void RefusesAReadItCannotProve(string shape)
    {
        CilInstruction[] read = shape switch
        {
            "a pointer source" => [I(Ldloc, 1), I(Ldloc, 0), Call(AddPointer)],
            "an integer argument" => [I(Ldarg, 1), I(Ldloc, 0), Call(Add)],
            "an integer local" => [I(Ldloc, 1), I(Ldloc, 0), Call(Add)],
            "an offset of another width" => [I(Ldarg, 0), I(Ldloc, 0), Call(AddNative)],
            "a product" => [I(Ldarg, 0), I(Ldloc, 0), I(Ldc, 1), I(CilOperation.Multiply), Call(Add)],
            "another local" => [I(Ldarg, 0), I(Ldloc, 1), Call(Add)],
            "a sum of locals" => [I(Ldarg, 0), I(Ldloc, 0), I(Ldloc, 1), I(CilOperation.Add), Call(Add)],
            _ => [I(Ldarg, 0), I(Ldloc, 0), Call(Add)],
        };

        Assert.Empty(Find(read,
            stores: shape == "a written reference" ? [(true, 0)] : [],
            addressed: shape == "an addressed reference" ? [(true, 0)] : [],
            targets: shape == "a target after the call" ? [8] : shape == "a target inside the address" ? [6] : []));
    }

    [Fact]
    public void SkipsACallWithNothingBeforeItInTheLoop()
    {
        var code = Numbered(I(Ldc, 0), I(Stloc, 0), Jump(CilOperation.Branch, 7), I(CilOperation.Nop), I(CilOperation.Nop),
            Call(Add), I(CilOperation.Nop), I(CilOperation.Return));
        var range = Counted(Loop()) with { ReadsFrom = 3, ReadsTo = 7 };

        Assert.Empty(new ByRefReadFinder(new Intrinsics(), new StoreBypassDecider()).Find(Body(code), range, [], [], [], []));
    }

    [Fact]
    public void LeavesAReadATestAlreadyCovers() => Assert.Equal([new(10, 12, null, 0)],
        Find([I(Ldarg, 0), I(Ldloc, 0), Call(Add), Call(NonZero), Load, I(Ldarg, 0), I(Ldloc, 0), Call(Add)]));

    [Fact]
    public void RequiresItsIntrinsics() => Assert.Throws<ArgumentNullException>(() => new ByRefReadFinder(null!, new StoreBypassDecider()));

    // The reads of Loop() with `read` as its address, what the loop writes among its stores.
    private static List<ByRefRead> Find(
        CilInstruction[] read,
        CliValueKind[]? locals = null,
        (bool Argument, int Index)[]? stores = null,
        (bool Argument, int Index)[]? addressed = null,
        int[]? targets = null)
    {
        var code = Loop(read);
        var body = Body(code, locals ?? []);
        var range = Counted(code);
        var written = Enumerable.Range(range.ReadsFrom, range.UpdateTo - range.ReadsFrom + 1)
            .Where(index => code[index].Operation == Stloc)
            .Select(index => (Argument: false, Index: ((CilOperand.Index)code[index].Operand).Value))
            .Concat(stores ?? [])
            .ToList();
        var reached = Targets(body);
        reached.UnionWith(targets ?? []);
        return new ByRefReadFinder(new Intrinsics(), new StoreBypassDecider()).Find(body, range, written, [.. addressed ?? []], reached, Branches(body));
    }
}
