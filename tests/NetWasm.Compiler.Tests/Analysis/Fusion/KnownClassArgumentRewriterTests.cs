// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.Analysis.KnownArguments;
using NetWasm.Compiler.Analysis.TypeFacts;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.KnownArguments;

namespace NetWasm.Compiler.Tests.Analysis.Fusion;

using static KnownArgumentTestKit;

public sealed class KnownClassArgumentRewriterTests
{
    private static readonly MethodInstanceModel Callee = Method("Callee", 10, 3, returns: false);

    // Arguments 2 and 0 have a class, and argument 1 none; the loop's branch goes to the first load.
    [Fact]
    public void AnArgumentOfAKnownClassIsReadFromALocalOfThatClass()
    {
        var body = Over(new KnownObjectOrNull(Square));
        var values = new Values(static held => held with { MaxStack = 9 });

        var written = new KnownClassArgumentRewriter(new Types(new() { [2] = Circle, [0] = Square }), values).Rewrite(body);

        Assert.Equal(9, written.MaxStack);
        Assert.Equal([Point, Square, Circle], written.LocalSignatureTypes);
        Assert.Equal([CliValueKind.ValueType, CliValueKind.ManagedReference, CliValueKind.ManagedReference], written.Locals);
        Assert.Equal(
            [(CilOperation.LoadArgument, 0), (CilOperation.StoreLocal, 1), (CilOperation.LoadArgument, 2), (CilOperation.StoreLocal, 2),
                (CilOperation.LoadLocal, 1), (CilOperation.Pop, null), (CilOperation.LoadArgument, 1), (CilOperation.Pop, null),
                (CilOperation.LoadLocal, 2), (CilOperation.BranchIfTrue, 4), (CilOperation.Return, null)],
            written.Instructions.Select(instruction => (instruction.Operation, instruction.Operand switch
            {
                CilOperand.Index index => index.Value,
                CilOperand.BranchTarget target => written.Instructions.ToList().FindIndex(other => other.Offset == target.Offset),
                _ => (int?)null,
            })));
    }

    [Fact]
    public void TheBodyStaysWhereNothingIsLearned()
    {
        var types = new Types(new() { [0] = Square });
        var body = Over(new KnownObjectOrNull(Square));

        Assert.Same(body, new KnownClassArgumentRewriter(types, new Values(static held => held)).Rewrite(body));
        Assert.Same(body, new KnownClassArgumentRewriter(new Types([]), new Unread()).Rewrite(body));
        foreach (var other in new[] { Over(KnownNull.Instance), body with { MethodInstance = Callee }, body with { MethodInstance = null } })
        {
            Assert.Same(other, new KnownClassArgumentRewriter(types, new Unread()).Rewrite(other));
        }
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new KnownClassArgumentRewriter(null!, new Unread()));
        Assert.Throws<ArgumentNullException>(() => new KnownClassArgumentRewriter(new Types([]), null!));
        Assert.Throws<ArgumentNullException>(() => new KnownClassArgumentRewriter(new Types([]), new Unread()).Rewrite(null!));
    }

    private static CilMethodBody Over(KnownValue value) => Body(Copy(Callee, new KnownArgument(0, value)),
        Argument(0, 0), Row(CilOperation.Pop, 1), Argument(1, 0), Row(CilOperation.Pop, 1),
        Argument(2, 0), Row(CilOperation.BranchIfTrue, 1, new CilOperand.BranchTarget(0)), Row(CilOperation.Return, 0)) with
    {
        Locals = [CliValueKind.ValueType],
        LocalSignatureTypes = [Point],
    };

    private sealed class Types(Dictionary<int, CliTypeIdentity> types) : ICopyArgumentTypeReader
    {
        public IReadOnlyDictionary<int, CliTypeIdentity> Read(CilMethodBody body) => types;
    }

    private sealed class Values(Func<CilMethodBody, CilMethodBody> rewrite) : IMethodSpecializer
    {
        public CilMethodBody Rewrite(CilMethodBody body) => rewrite(body);
    }

    private sealed class Unread : IMethodSpecializer
    {
        public CilMethodBody Rewrite(CilMethodBody body) => throw new InvalidOperationException("The rules were applied.");
    }
}
