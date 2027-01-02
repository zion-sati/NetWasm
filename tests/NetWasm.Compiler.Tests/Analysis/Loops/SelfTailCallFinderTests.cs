// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops;

public sealed class SelfTailCallFinderTests
{
    private static readonly AssemblyIdentity Assembly = new("fixture");
    private static readonly MethodDefinitionModel Self = Method(1);
    private static readonly MethodDefinitionModel Other = Method(2);

    // Two tail calls of itself; a call whose result is used, a tail call of another method and one nothing resolves.
    [Fact]
    public void FindsEachCallOfItselfThatAReturnFollows()
    {
        var body = Body(Self,
            Call(Self), Op(CilOperation.Return),
            Call(Self), Op(CilOperation.Negate), Op(CilOperation.Return),
            Call(Other), Op(CilOperation.Return),
            Op(CilOperation.Call), Op(CilOperation.Return),
            Call(Self), Op(CilOperation.Return),
            Call(Self));

        Assert.Equal([0, 9], Finder().Find(body));
    }

    [Fact]
    public void ACallThatSuspendsOrIsVirtualIsNone() =>
        Assert.Empty(Finder().Find(Body(Self,
            Call(Self) with { Suspends = true }, Op(CilOperation.Return),
            Call(Self) with { Operation = CilOperation.CallVirtual }, Op(CilOperation.Return))));

    [Fact]
    public void AnInstanceMethodAndABodyOfNoInstanceHaveNone()
    {
        CilInstruction[] tail = [Call(Self), Op(CilOperation.Return)];

        Assert.Empty(Finder().Find(Body(Self with { IsStatic = false }, tail)));
        Assert.Empty(Finder().Find(Body(Self, tail) with { MethodInstance = null }));
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        Assert.Throws<ArgumentNullException>(() => new SelfTailCallFinder(null!));
        Assert.Throws<ArgumentNullException>(() => Finder().Find(null!));
    }

    private static SelfTailCallFinder Finder() => new(new Calls());

    private static MethodDefinitionModel Method(int row) =>
        new(new(Assembly, 0x06000000 | row), new(Assembly, 0x02000001), "F", true, MethodSignatureModel.Create(CliValueKind.I4), 0);

    private static MethodInstanceModel Instance(MethodDefinitionModel method) =>
        new(method, CliTypeIdentity.Named(Assembly, "Fixture", "Recursion", false), [], method.Signature);

    private static CilMethodBody Body(MethodDefinitionModel method, params CilInstruction[] instructions) =>
        new(method, 1, [], [.. instructions.Select(static (instruction, index) => instruction with { Offset = index, NextOffset = index + 1 })])
        {
            MethodInstance = Instance(method),
        };

    private static CilInstruction Op(CilOperation operation) => new(0, 1, operation, new CilOperand.None());

    private static CilInstruction Call(MethodDefinitionModel method) =>
        new(0, 1, CilOperation.Call, new CilOperand.MethodInstance(Instance(method)));

    private sealed class Calls : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) => (instruction.Operand as CilOperand.MethodInstance)?.Value;
    }
}
