// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.Barebones.Records;
using NetWasm.Compiler.Tests.Analysis;
using NetWasm.Compiler.Tests.Analysis.Reachability.Expansion;

namespace NetWasm.Compiler.Tests.Pipeline.Barebones.Records;

public sealed class RecordTypeRewriterTests
{
    private readonly World _world = new();

    public RecordTypeRewriterTests() => _world.Define("NetWasm.RecordType`1", 1, "Get");

    [Fact]
    public void ARecordAsksTheLibraryForItsType()
    {
        var row = BarebonesFixtures.Class("Row");
        var body = Property("get_EqualityContract", row);

        var read = Rewriter().Rewrite(body);

        Assert.Equal([CilOperation.Nop, CilOperation.Call, CilOperation.Return], read.Instructions.Select(static instruction => instruction.Operation));
        Assert.Equal(body.Instructions.Select(static instruction => instruction.Offset), read.Instructions.Select(static instruction => instruction.Offset));
        var called = Assert.IsType<CilOperand.MethodInstance>(read.Instructions[1].Operand).Value;
        Assert.Equal("Get", called.Definition.Name);
        Assert.Equal(row, Assert.Single(called.DeclaringType.TypeArguments));
    }

    [Fact]
    public void OtherCodeKeepsItsTypeof()
    {
        var other = Property("get_Contract", BarebonesFixtures.Class("Row"));
        var open = Property("get_EqualityContract", CliTypeIdentity.GenericInstantiation(
            BarebonesFixtures.Class("Row`1"), [CliTypeIdentity.GenericParameter(method: false, 0)]));
        var longer = Property("get_EqualityContract", BarebonesFixtures.Class("Row"));
        longer = longer with { Instructions = longer.Instructions.Add(new(7, 8, CilOperation.Return, new CilOperand.None())) };

        foreach (var body in new[] { other, open, longer })
            Assert.Same(body, Rewriter().Rewrite(body));
    }

    [Fact]
    public void MissingInputsAreRefused()
    {
        Assert.Throws<ArgumentNullException>("types", () => new RecordTypeRewriter(null!, _world, _world));
        Assert.Throws<ArgumentNullException>("methods", () => new RecordTypeRewriter(_world, null!, _world));
        Assert.Throws<ArgumentNullException>("methodInstances", () => new RecordTypeRewriter(_world, _world, null!));
        Assert.Throws<ArgumentNullException>("body", () => Rewriter().Rewrite(null!));
    }

    private RecordTypeRewriter Rewriter() => new(_world, _world, _world);

    private static CilMethodBody Property(string name, CliTypeIdentity type) => new(ValidationTestData.Method() with { Name = name }, 1, [],
    [
        new(0, 5, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(type)),
        new(5, 6, CilOperation.Call, new CilOperand.None()),
        new(6, 7, CilOperation.Return, new CilOperand.None()),
    ]);
}
