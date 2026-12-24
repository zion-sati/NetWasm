// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.StackValidation;
using NetWasm.Compiler.Core;
using System.Collections.Immutable;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;

namespace NetWasm.Compiler.ControlFlow.Tests.StackValidation;

// Runs a rule on a stack written as its kinds, the deepest first, and tells what it leaves: the kinds, then each coercion,
// or why the instruction is invalid.
internal static class StackRuns
{
    internal static readonly CliTypeIdentity Long = CliTypeIdentity.Primitive("primitive:i8", CliValueKind.I8);
    internal static readonly CilOperand LongType = new CilOperand.TypeIdentity(Long);

    internal static string Run(IInstructionStackRule rule, CilOperation operation, string entry, CilOperand? operand = null)
    {
        Assert.Contains(operation, rule.Operations);
        return Run(rule, entry, 0, I(0, operation, operand));
    }

    // The instruction at an index of a method, a static one of an int32 argument unless told otherwise.
    internal static string Run(IInstructionStackRule rule, string entry, int at, params CilInstruction[] instructions) =>
        Run(rule.Apply, entry, Body(CliValueKind.Void, 8, [], instructions), at);

    internal static string Run(Action<EvaluationStack> action, string entry, CilMethodBody? body = null, int at = 0)
    {
        body ??= Body(CliValueKind.Void, 8, [], I(0, CilOperation.Nop));
        var coercions = new List<ImplicitCoercion>();
        var stack = new EvaluationStack(body, body.Instructions[at], Kinds(entry), coercions);
        try
        {
            action(stack);
        }
        catch (CompilerException failure)
        {
            Assert.Equal((DiagnosticCode.InvalidCil, body.Instructions[at].Offset), (failure.Diagnostic.Code, failure.Diagnostic.IlOffset));
            return "invalid: " + failure.Diagnostic.Message;
        }
        return string.Join(" ", stack.Share()) +
            string.Concat(coercions.Select(coercion => $"; {coercion.StackIndex} {coercion.From} to {coercion.To}"));
    }

    internal static ImmutableArray<CliValueKind> Kinds(string kinds) =>
        [.. kinds.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(Enum.Parse<CliValueKind>)];
}
