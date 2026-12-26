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
internal sealed class WithheldCodeVerifier(IValueFlowRunner runner, IValueFlowRunner closerRunner) : IWithheldCodeVerifier
{
    private readonly IValueFlowRunner _runner = runner ?? throw new ArgumentNullException(nameof(runner));
    private readonly IValueFlowRunner _closerRunner = closerRunner ?? throw new ArgumentNullException(nameof(closerRunner));

    public void Verify(ReachableProgram program, ReachabilityRoots roots)
    {
        ArgumentNullException.ThrowIfNull(program);
        if (!program.Methods.Values.Concat(program.ConstructedMethods.Values)
            .Any(static method => method.Body.Instructions.Any(IsStop)))
        {
            return;
        }
        if (ReachedStop(_runner, program, roots) is null || ReachedStop(_closerRunner, program, roots) is not { } reached) return;
        throw new CompilerException(new CompilerDiagnostic(DiagnosticCode.CompilerInvariant,
            $"The compiler left out code of {reached.Method.CanonicalName} at {reached.Stop.Offset:x4} that the program " +
            "may reach. This is a defect of the compiler: please report it with this message. Set " +
            "NetWasmManagedUntakenBranchElimination to Disabled to build the program meanwhile."));
    }

    private static (MethodInstanceModel Method, CilInstruction Stop)? ReachedStop(
        IValueFlowRunner runner, ReachableProgram program, ReachabilityRoots roots)
    {
        foreach (var method in runner.Run(program, roots, [ValueFlowScope.EnumsBooleansAndNull]).Results[0].Methods)
        {
            foreach (var block in method.Body.ControlFlow.Graph.Blocks)
            {
                if (method.Ends(block.Index) && IsStop(block.Terminator)) return (method.Body.Method, block.Terminator);
            }
        }
        return null;
    }

    private static bool IsStop(CilInstruction instruction) => instruction.Operand is CilOperand.NeverRuns { RuledOut: true };
}
