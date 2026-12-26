// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Contradictions;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.Constants;

// Monitor.OwnershipObserved answers whether the program can observe which objects are entered: true as written, false
// over the whole program once no reachable code names Monitor.Exit or Monitor.IsEntered, by a call or in any other way.
// A lock statement's exit, and an exit its method's own entry of the same argument precedes, call Monitor.ExitHeld
// instead (MonitorExitPairingRewriter), which finds its object entered; Wait, Pulse and PulseAll ask IsEntered. Each
// call of the query then loads false, and the code it decides folds: entering and exiting a monitor only check their
// arguments, and the list of entered objects goes. A program that names either keeps the call, which returns true. The
// fact needs the program to have stopped growing, as any fact about all of it does, so it runs with the optimizations.
// Once folded it cannot be taken back, so a later round that finds either named has that resolved
// (ContradictionResolvingReducer). An analysis held to a whole program's answers (IProgramFactRecorder.Held) folds only
// where that program did.
internal sealed class MonitorOwnershipFactProgramReducer(
    ITypeFinder types,
    IMethodRepository methods,
    IMethodSpecializer rewrites,
    IProgramFactRecorder facts,
    IProgramContradictionRecorder contradictions) : IReachableProgramReducer
{
    private readonly ITypeFinder _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly IMethodSpecializer _rewrites = rewrites ?? throw new ArgumentNullException(nameof(rewrites));
    private readonly IProgramFactRecorder _facts = facts ?? throw new ArgumentNullException(nameof(facts));
    private readonly IProgramContradictionRecorder _contradictions =
        contradictions ?? throw new ArgumentNullException(nameof(contradictions));
    private MonitorMembers? _members;
    private bool _folded;

    public ImmutableDictionary<string, CilMethodBody> Reduce(ReachableProgram program, ReachabilityRoots roots)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(roots);
        var bodies = program.Methods.Values.Concat(program.ConstructedMethods.Values)
            .DistinctBy(body => body.Method.CanonicalName, StringComparer.Ordinal)
            .ToArray();
        // A program asks only through Monitor, so one that asks has the core library's members.
        var asking = bodies.Where(body => Asking(body.Body.Instructions).Any()).ToArray();
        if (asking.Length == 0 && !_folded) return ImmutableDictionary<string, CilMethodBody>.Empty;
        var observed = _facts.Held?.OwnershipObserved == true || bodies.Any(body => body.Body.Instructions.Any(Names));
        if (observed && _folded)
        {
            _contradictions.Record(
                "The program names Monitor.Exit or Monitor.IsEntered after its monitors stopped recording which objects are entered.");
        }
        if (observed || asking.Length == 0) return ImmutableDictionary<string, CilMethodBody>.Empty;
        _folded = true;
        _facts.Record(new MonitorOwnershipFolded());
        var result = ImmutableDictionary.CreateBuilder<string, CilMethodBody>(StringComparer.Ordinal);
        foreach (var body in asking)
        {
            var instructions = body.Body.Instructions;
            var replacements = instructions.Select(instruction => new List<CilInstruction> { instruction }).ToArray();
            foreach (var at in Asking(instructions))
            {
                replacements[at] = [instructions[at] with { Operation = CilOperation.LoadInt32, Operand = new CilOperand.ConstantI4(0) }];
            }
            result.Add(body.Method.CanonicalName, _rewrites.Rewrite(RenumberedInstructions.Splice(body.Body, replacements)));
        }
        return result.ToImmutable();
    }

    // A call whose result is dropped has had its answer read already, as true (ConstantReturnProgramReducer).
    private IEnumerable<int> Asking(ImmutableArray<CilInstruction> instructions)
    {
        for (var at = 0; at < instructions.Length; at++)
        {
            if (instructions[at] is
                {
                    Operation: CilOperation.Call,
                    Operand: CilOperand.MethodInstance { Value.Definition: { Name: "OwnershipObserved", IsStatic: true } method }
                } &&
                !(at + 1 < instructions.Length && instructions[at + 1].Operation == CilOperation.Pop) &&
                method.Key == Members().Query)
            {
                yield return at;
            }
        }
    }

    // Any operand naming either: a call, a function pointer, or the method token a delegate's construction became.
    private bool Names(CilInstruction instruction) =>
        instruction.Operand is CilOperand.MethodInstance { Value.Definition: { Name: "Exit" or "IsEntered", IsStatic: true } method } &&
        Members().Observers.Contains(method.Key);

    private MonitorMembers Members()
    {
        if (_members is not null) return _members;
        var monitor = _types.FindType("System.Threading.Monitor", "a lock statement").Methods.Select(_methods.GetMethod)
            .Where(method => method.IsStatic).ToArray();
        return _members = new MonitorMembers(
            monitor.ContractMember(method => method.Name == "OwnershipObserved", "System.Threading.Monitor", "OwnershipObserved",
                "as a static method").Key,
            [.. monitor.Where(method => method.Name is "Exit" or "IsEntered").Select(method => method.Key)]);
    }

    private sealed record MonitorMembers(EntityKey Query, ImmutableHashSet<EntityKey> Observers);
}
