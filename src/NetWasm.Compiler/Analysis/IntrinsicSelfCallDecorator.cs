// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// Upstream writes some [Intrinsic] core library methods as a call of themselves, for the JIT to replace with an
// instruction (double.MultiplyAddEstimate, Math.ReciprocalEstimate). Without a NetWasm intrinsic for the method such a
// body recurses until the stack overflows, at run time; this fails the compile instead, naming the method: a reachable
// [Intrinsic] method the registry has no intrinsic for whose body calls itself before any branch or return. The
// reachability analysis binds the method's canonical name and the dependency chain that reached it to the diagnostic.
internal sealed class IntrinsicSelfCallDecorator(
    IReachabilityInstructionAnalyzer instructions,
    ICalledMethodResolver calledMethods,
    IRuntimeIntrinsicRegistry intrinsics) : IReachabilityInstructionAnalyzer
{
    private readonly IReachabilityInstructionAnalyzer _instructions =
        instructions ?? throw new ArgumentNullException(nameof(instructions));
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly IRuntimeIntrinsicRegistry _intrinsics = intrinsics ?? throw new ArgumentNullException(nameof(intrinsics));

    public ReachabilityInstructionAnalysis Analyze(ReachabilityInstructionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var method = request.Method.Definition;
        if (method.IsIntrinsic && !_intrinsics.TryGetIntrinsic(method.Key, out _) && CallsItselfFirst(request.Body, method))
        {
            throw new CompilerException(new CompilerDiagnostic(
                DiagnosticCode.UnsupportedCil,
                $"{method.Name} is an [Intrinsic] method that calls itself, for a JIT to replace with an instruction; " +
                "NetWasm has no intrinsic for it, so the call would recurse without end. Give the core library a body " +
                "that computes the result (as the method's MONO branch does)."));
        }
        return _instructions.Analyze(request);
    }

    // A call of the method itself before the body first branches or returns.
    private bool CallsItselfFirst(CilMethodBody body, MethodDefinitionModel method)
    {
        foreach (var instruction in body.Instructions)
        {
            if (instruction.Operand is CilOperand.BranchTarget ||
                instruction.Operation is CilOperation.Return or CilOperation.Throw)
            {
                return false;
            }
            if (instruction.Operation is CilOperation.Call or CilOperation.CallVirtual &&
                _calledMethods.Resolve(instruction) is { } called && called.Definition.Key == method.Key)
            {
                return true;
            }
        }
        return false;
    }
}
