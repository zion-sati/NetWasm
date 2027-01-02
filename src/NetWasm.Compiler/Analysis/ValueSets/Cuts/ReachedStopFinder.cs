// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Analysis.ValueSets.Reach;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.Cuts;

// The values are followed again, from nothing, through the code the later reductions left, and which instructions end is found
// again with them: nothing is taken from the cut. A program with no stop in it is not
// analyzed again. A caller that has inlined methods since may hold more variables than are followed block by block, so one no
// value leads to can look reached: a stop is reported only when following the variables more closely leads to it too.
internal sealed class ReachedStopFinder(IValueFlowRunner runner, IValueFlowRunner closerRunner) : IReachedStopFinder
{
    private readonly IValueFlowRunner _runner = runner ?? throw new ArgumentNullException(nameof(runner));
    private readonly IValueFlowRunner _closerRunner = closerRunner ?? throw new ArgumentNullException(nameof(closerRunner));

    public ReachedStop? Find(ReachableProgram program, ReachabilityRoots roots)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(roots);
        return program.Methods.Values.Concat(program.ConstructedMethods.Values)
            .Any(static method => method.Body.Instructions.Any(IsStop)) && First(_runner, program, roots) is not null
            ? First(_closerRunner, program, roots)
            : null;
    }

    private static ReachedStop? First(IValueFlowRunner runner, ReachableProgram program, ReachabilityRoots roots)
    {
        foreach (var method in runner.Run(program, roots, [ValueFlowScope.EnumsBooleansAndNull]).Results[0].Methods)
        {
            foreach (var block in method.Body.ControlFlow.Graph.Blocks)
            {
                if (method.Ends(block.Index) && IsStop(block.Terminator)) return new(method.Body.Method, block.Terminator);
            }
        }
        return null;
    }

    private static bool IsStop(CilInstruction instruction) => instruction.Operand is CilOperand.NeverRuns { RuledOut: true };
}
