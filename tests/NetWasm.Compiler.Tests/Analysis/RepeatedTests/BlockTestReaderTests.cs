// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.RepeatedTests;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.RepeatedTests;

using static RepeatedTestKit;

public sealed class BlockTestReaderTests
{
    public static TheoryData<string> Shapes() => [.. Cases.Keys];

    [Theory]
    [MemberData(nameof(Shapes))]
    public void ReadsTheTestTheFirstBlockEndsIn(string shape)
    {
        var (write, expected) = Cases[shape];
        var graph = Graphs.Build(Body(write));

        var tests = new BlockTestReader(new BranchOrderReader()).Read(Stacks.Validate(graph));

        Assert.Equal(expected, tests.TryGetValue(graph.Entry.Index, out var test)
            ? $"{Render(test.Loads)} {test.Order.Taken} at {test.First} to {test.Branch}" : "");
        Assert.Equal(expected.Length == 0 ? 0 : 1, tests.Count);
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new BlockTestReader(null!));
        Assert.Throws<ArgumentNullException>(() => new BlockTestReader(new BranchOrderReader()).Read(null!));
    }

    private static readonly Dictionary<string, (Func<CilBuilder, CilBuilder> Write, string Expected)> Cases = new()
    {
        ["two locals"] = (static code => code.Get(0).Get(1).Branch(CilOperation.BranchIfLessThanSigned, "end").Label("end").Return(),
            "LoadLocal:0 LoadLocal:1 Below at 0 to 2"),
        ["an argument and a constant past a nop"] = (static code => code.Argument(0).Op(CilOperation.Nop).Op(CilOperation.LoadInt32, 7)
            .Op(CilOperation.Nop).Branch(CilOperation.BranchIfEqual, "end").Label("end").Return(), "LoadArgument:0 LoadInt32:7 Same at 0 to 4"),
        ["a long and a constant"] = (static code => code.Get(2).Op(CilOperation.LoadInt64, 9)
            .Branch(CilOperation.BranchIfGreaterThanSigned, "end").Label("end").Return(), "LoadLocal:2 LoadInt64:9 Above at 0 to 2"),
        ["one reference"] = (static code => code.Argument(1).Branch(CilOperation.BranchIfFalse, "end").Label("end").Return(),
            "LoadArgument:1 Same at 0 to 1"),
        ["what comes before the loads"] = (static code => code.Get(1).Set(0).Get(0).Branch(CilOperation.BranchIfFalse, "end").Label("end")
            .Return(), "LoadLocal:0 Same at 2 to 3"),
        ["a computed value"] = (static code => code.Get(0).Get(1).Op(CilOperation.Add).Branch(CilOperation.BranchIfFalse, "end").Label("end")
            .Return(), ""),
        ["one value computed"] = (static code => code.Get(0).Op(CilOperation.Negate).Get(1).Branch(CilOperation.BranchIfEqual, "end")
            .Label("end").Return(), ""),
        ["floating values"] = (static code => code.Get(3).Get(3).Branch(CilOperation.BranchIfLessThanSigned, "end").Label("end").Return(), ""),
        ["no test"] = (static code => code.Branch(CilOperation.Branch, "end").Label("end").Return(), ""),
    };
}
