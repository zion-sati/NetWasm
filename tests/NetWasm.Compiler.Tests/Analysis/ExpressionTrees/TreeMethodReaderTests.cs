// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ExpressionTrees;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Constants.ConstantRewriteTestSupport;

namespace NetWasm.Compiler.Tests.Analysis.ExpressionTrees;

public sealed class TreeMethodReaderTests
{
    private static readonly MethodSignatureModel None = MethodSignatureModel.Create(CliValueKind.Void);
    private static readonly DeclaredTypeFixture Methods = new("System.Reflection", "MethodBase", ("GetMethodFromHandle", true, None), ("Other", true, None));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AMethodNamedByItsTokenIsRead(bool withDeclaringType)
    {
        var instructions = Tree(withDeclaringType);

        Assert.Same(Methods.Instance(1).Definition, Reader(Methods).Read(instructions, instructions.Length)!.Definition);
        Assert.Null(Reader(Methods).Read(instructions, instructions.Length - 1));
        Assert.Null(Reader(Methods).Read(instructions[1..], instructions.Length - 1));
        Assert.Null(Reader(Methods).Read(instructions, 2));
    }

    [Fact]
    public void AnotherValueIsNotAMethod()
    {
        var tree = Tree(withDeclaringType: false);

        Assert.Null(Reader(Methods).Read(tree.SetItem(0, Instruction(0, CilOperation.LoadNull)), 3));
        Assert.Null(Reader(Methods).Read(tree.SetItem(1, Call(1, 1)), 3));
        Assert.Null(Reader(Methods).Read(tree.SetItem(1, Instruction(1, CilOperation.LoadNull)), 3));
        Assert.Null(Reader(new("Fixture", "MethodBase", ("GetMethodFromHandle", true, None), ("Other", true, None))).Read(tree, 3));
        Assert.Null(Reader(Methods).Read(tree.SetItem(1, Instruction(1, CilOperation.Call)), 3));
    }

    [Fact]
    public void ItNeedsItsCollaborators()
    {
        Assert.Throws<ArgumentNullException>("calledMethods", () => new TreeMethodReader(null!, Methods));
        Assert.Throws<ArgumentNullException>("symbols", () => new TreeMethodReader(Methods, null!));
    }

    private static TreeMethodReader Reader(DeclaredTypeFixture fixture) => new(fixture, fixture);

    private static ImmutableArray<CilInstruction> Tree(bool withDeclaringType) =>
    [
        Instruction(0, CilOperation.LoadMethodToken, new CilOperand.MethodInstance(Methods.Instance(1))),
        .. withDeclaringType ? [Instruction(5, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(Methods.Identity))] : Array.Empty<CilInstruction>(),
        Call(10, 0),
        Instruction(15, CilOperation.CastClass, new CilOperand.TypeIdentity(Methods.Identity)),
    ];

    private static CilInstruction Call(int offset, int method) =>
        Instruction(offset, CilOperation.Call, new CilOperand.MethodInstance(Methods.Instance(method)));
}
