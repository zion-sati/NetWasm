// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.Catalogs;
using NetWasm.Compiler.ComponentModel.Raw;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.ComponentModel.Raw;

public sealed class WitInterfaceFunctionMergerTests
{
    private readonly IWitInterfaceFunctionMerger _merger = Assert.IsAssignableFrom<IWitInterfaceFunctionMerger>(new WitInterfaceFunctionMerger());

    [Fact]
    public void OrdersTheFunctionsOfBothByInterfaceThenName()
    {
        var merged = _merger.Merge(
            [Function("example:b/api@1.0.0", "alpha", [], []), Function("example:a/api@1.0.0", "zeta", [], [])],
            [Function("example:a/api@1.0.0", "alpha", ["u32"], ["s32"])]);

        Assert.Equal(
            [("example:a/api@1.0.0", "alpha"), ("example:a/api@1.0.0", "zeta"), ("example:b/api@1.0.0", "alpha")],
            merged.Select(function => (function.Interface, function.Name)));
    }

    [Fact]
    public void CoalescesAFunctionBothDeclareTheSame()
    {
        var merged = _merger.Merge(
            [Function("example:shared/api@1.0.0", "same", ["u32"], ["s32"])],
            [Function("example:shared/api@1.0.0", "same", ["u32"], ["s32"])]);

        Assert.Single(merged);
    }

    [Theory]
    [InlineData("parameters")]
    [InlineData("results")]
    public void RejectsAFunctionTheTwoDeclareDifferently(string drift)
    {
        var runtime = Function("example:shared/api@1.0.0", "same", ["u32"], ["s32"]);
        var application = drift == "parameters"
            ? Function("example:shared/api@1.0.0", "same", ["bool"], ["s32"])
            : Function("example:shared/api@1.0.0", "same", ["u32"], ["bool"]);

        var failure = Assert.Throws<CompilerException>(() => _merger.Merge([application], [runtime]));

        Assert.Equal(DiagnosticCode.ComponentContract, failure.Diagnostic.Code);
    }

    [Fact]
    public void RejectsAMissingFunction()
    {
        Assert.Throws<ArgumentNullException>(() => _merger.Merge([null!], []));
    }

    [Fact]
    public void NothingMergesToNothing()
    {
        Assert.Empty(_merger.Merge([], []));
    }

    private static WitInterfaceFunction Function(
        string interfaceName, string name, ImmutableArray<string> parameters, ImmutableArray<string> results) =>
        new(interfaceName, name, parameters, results);
}
