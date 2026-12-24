// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.TypeNames;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.TypeNames;

using static Constants.ConstantRewriteTestSupport;

// Methods that make the Type of a type they name, and what the rules that write such a type's name as text depend on.
internal static class KnownTypeNameFixtures
{
    public static readonly CliTypeIdentity Known = Named("Fixture", "Known");
    public static readonly CliTypeIdentity Other = Named("Fixture", "Other");

    public static CliTypeIdentity Named(string space, string name) => CliTypeIdentity.Named(Assembly, space, name, false);

    // typeof(T): its token, then the Type made of it.
    public static CilInstruction Token(int offset) => Instruction(offset, CilOperation.LoadInt32, new CilOperand.ConstantI4(1));

    public static CilInstruction TypeOf(int offset, CliTypeIdentity type) =>
        Instruction(offset, CilOperation.MaterializeType, new CilOperand.TypeIdentity(type));

    public static CilInstruction[] Returns(int offset) =>
    [
        Instruction(offset, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
        Instruction(offset + 1, CilOperation.Return),
    ];

    public static CilInstruction[] Drops(int offset) => [Instruction(offset, CilOperation.Pop), .. Returns(offset + 1)];

    public static string Text(CilInstruction instruction)
    {
        Assert.Equal(CilOperation.LoadString, instruction.Operation);
        return Assert.IsType<CilOperand.UserString>(instruction.Operand).Value;
    }

    public static KnownTypeBodyAnalyzer Analyzer(IControlFlowGraphBuilder? graphs = null) =>
        new(new KnownTypeObjectReader(), graphs ?? new ControlFlowGraphBuilderFactory().Create(), Stacks(), Origins(),
            new ReachingStores(StoredSlots.Locals with { EnteredWithValue = true }));

    public static ITypedStackValidator Stacks()
    {
        var facts = new MethodFacts();
        return new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(facts, facts, facts);
    }

    public static IStackSlotOriginAnalyzer Origins() =>
        new StackSlotOriginAnalyzer(new PushedValueCounter(OperandCalledMethodResolver.Instance));
}

internal sealed class KindNames : IClosedTypeNameReader
{
    public string? Read(TypeNameKind kind, CliTypeIdentity type) => $"{kind} of {type.FullName}";
}

internal sealed class NoGraphs : IControlFlowGraphBuilder
{
    public ControlFlowGraph Build(CilMethodBody body) => throw new InvalidOperationException("The method was analyzed.");
}
