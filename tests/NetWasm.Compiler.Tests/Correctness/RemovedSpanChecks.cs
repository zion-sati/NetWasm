// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Correctness;

// Compiles a corpus program with a compiler that is wrong on purpose: in the methods named Victim, every branch around a
// ThrowIndexOutOfRangeException call is settled as never throwing, once the method is optimized.
public class RemovedSpanChecks : DispatchProxy
{
    private IManagedMethodOptimizer _inner = null!;
    private ICalledMethodResolver _calledMethods = null!;

    internal static ICorpusApplicationCompiler Compiler { get; } = new MutantApplicationCompiler(Around);

    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
    {
        var result = targetMethod!.Invoke(_inner, BindingFlags.DoNotWrapExceptions, null, args, null);
        return result is CilMethodBody body && body.Method.Name == "Victim" ? Remove(body) : result;
    }

    private static IManagedMethodOptimizer Around(IManagedMethodOptimizer inner, ICalledMethodResolver calledMethods)
    {
        var proxy = Create<IManagedMethodOptimizer, RemovedSpanChecks>();
        ((RemovedSpanChecks)(object)proxy)._inner = inner;
        ((RemovedSpanChecks)(object)proxy)._calledMethods = calledMethods;
        return proxy;
    }

    private CilMethodBody Remove(CilMethodBody body)
    {
        var instructions = body.Instructions;
        var replacements = instructions.Select(static instruction => new List<CilInstruction> { instruction }).ToArray();
        var removed = false;
        for (var index = 0; index < instructions.Length; index++)
        {
            var branch = instructions[index];
            if (branch.Operation is < CilOperation.BranchIfTrue or > CilOperation.BranchIfLessThanOrEqualUnsigned ||
                branch.Operand is not CilOperand.BranchTarget target)
                continue;
            var taken = Throws(instructions.First(instruction => instruction.Offset == target.Offset));
            var next = Throws(instructions[index + 1]);
            if (taken == next) continue;
            var pops = branch.Operation is CilOperation.BranchIfTrue or CilOperation.BranchIfFalse ? 1 : 2;
            replacements[index] = [.. Enumerable.Repeat(branch with { Operation = CilOperation.Pop, Operand = new CilOperand.None() }, pops)];
            if (next) replacements[index].Add(branch with { Operation = CilOperation.Branch });
            removed = true;
        }
        return removed
            ? ConstantBranchFoldingFactory.Create(new ControlFlowGraphBuilderFactory().Create()).Rewrite(RenumberedInstructions.Splice(body, replacements))
            : body;
    }

    private bool Throws(CilInstruction instruction) =>
        instruction.Operation == CilOperation.Call &&
        _calledMethods.Resolve(instruction)?.Definition.Name == "ThrowIndexOutOfRangeException";
}
