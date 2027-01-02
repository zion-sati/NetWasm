// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Reachability;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// A virtual or interface call whose dispatch site has no target in the whole program can only be reached
// with a null receiver, since no object the program allocates implements the method, so it always throws
// NullReferenceException: the call becomes a throw of its receiver (a throw of null raises that exception), its other
// arguments' pushes go, and the code after it is unreachable, which the specializer removes. MemoryMarshal.TryGetArray's
// MemoryManager<T> path, in a program that makes no MemoryManager<T>, then no longer takes a local's address, so a
// caller it is inlined into needs no frame for it. A call whose receiver flow bound admitted no target while the
// program makes types that implement its slot keeps its dispatch: a receiver the bound missed (one re-typed by
// Unsafe.As outside its contract) stops the program there (ManagedExceptionKind.DispatchMiss), or fails the audit,
// instead of being thrown here as a NullReferenceException a handler could catch. In an audit build every bounded
// call keeps its dispatch.
internal sealed class UnimplementedVirtualCallProgramReducer(
    IDelegateTypeRecognizer delegates,
    IMethodSpecializer rewrites,
    IBranchTargetFinder branchTargets,
    IFailedCheckClassifier failedChecks,
    bool auditsReceivers = false) : IReachableProgramReducer
{
    private readonly IDelegateTypeRecognizer _delegates = delegates ?? throw new ArgumentNullException(nameof(delegates));
    private readonly IMethodSpecializer _rewrites = rewrites ?? throw new ArgumentNullException(nameof(rewrites));
    private readonly IBranchTargetFinder _branchTargets = branchTargets ?? throw new ArgumentNullException(nameof(branchTargets));
    private readonly IFailedCheckClassifier _failedChecks = failedChecks ?? throw new ArgumentNullException(nameof(failedChecks));

    public ImmutableDictionary<string, CilMethodBody> Reduce(ReachableProgram program, ReachabilityRoots roots)
    {
        ArgumentNullException.ThrowIfNull(program);
        var result = ImmutableDictionary.CreateBuilder<string, CilMethodBody>(StringComparer.Ordinal);
        foreach (var method in program.Methods.Values.Concat(program.ConstructedMethods.Values)
            .DistinctBy(body => body.Method.CanonicalName, StringComparer.Ordinal))
        {
            var instructions = method.Body.Instructions;
            List<CilInstruction>[]? replacements = null;
            IReadOnlySet<int>? targets = null;
            for (var index = 0; index < instructions.Length; index++)
            {
                if (instructions[index] is not
                    {
                        Operation: CilOperation.CallVirtual, Operand: CilOperand.MethodInstance { Value: var called },
                    } call ||
                    CilPrefixes.IsConstrained(instructions, index) ||
                    called.Definition.IsStatic || called.DeclaringType.IsValueType || _delegates.Recognize(called.DeclaringType) ||
                    !program.DispatchCallSites.TryGetValue($"{method.Method.CanonicalName}@{call.Offset:x8}", out var site) ||
                    site.Targets.IsDefault || !site.Targets.IsEmpty ||
                    // Targets the receiver flow chose are empty because nothing reached the call on the paths the flow
                    // follows, not because nothing implements the method: a receiver it missed fails loudly where the
                    // call dispatches (it stops the program), rather than being thrown here in place of an exception.
                    site.PreciseTargets || site.BoundedTargets && (auditsReceivers || !site.SlotUnimplemented))
                {
                    continue;
                }
                targets ??= _branchTargets.Find(instructions);
                replacements ??= [.. instructions.Select(original => new List<CilInstruction> { original })];
                // The arguments above the receiver: pushes that only push, right before the call, go; others are popped.
                var arguments = called.Signature.ParameterTypes.Length;
                var removed = 0;
                while (removed < arguments && index - 1 - removed >= 0 &&
                    IsPush(instructions[index - 1 - removed].Operation) &&
                    !targets.Contains(instructions[index - 1 - removed].Offset) &&
                    !targets.Contains(instructions[index - removed].Offset))
                {
                    removed++;
                }
                if (removed != arguments) removed = 0;
                for (var argument = 1; argument <= removed; argument++)
                {
                    replacements[index - argument] = [Nop(instructions[index - argument])];
                }
                var replacement = new List<CilInstruction>();
                for (var pop = 0; pop < arguments - removed; pop++)
                {
                    replacement.Add(call with { Operation = CilOperation.Pop, Operand = new CilOperand.None() });
                }
                replacement.Add(call with { Operation = CilOperation.Throw, Operand = Thrown() });
                replacements[index] = replacement;
            }
            if (replacements is not null)
            {
                result.Add(method.Method.CanonicalName, _rewrites.Rewrite(RenumberedInstructions.Splice(method.Body, replacements)));
            }
        }
        return result.ToImmutable();
    }

    // Where a failed check stops the program, so does this one, and the program needs nothing that throws.
    private CilOperand Thrown() =>
        _failedChecks.Throws(ManagedExceptionKind.NullReference) ? new CilOperand.None() : new CilOperand.NeverRuns();

    private static CilInstruction Nop(CilInstruction instruction) =>
        instruction with { Operation = CilOperation.Nop, Operand = new CilOperand.None() };

    private static bool IsPush(CilOperation operation) => operation is CilOperation.LoadLocal or
        CilOperation.LoadLocalAddress or CilOperation.LoadArgument or CilOperation.LoadArgumentAddress or
        CilOperation.LoadInt32 or CilOperation.LoadInt64 or CilOperation.LoadFloat32 or CilOperation.LoadFloat64 or CilOperation.LoadVector128 or
        CilOperation.LoadNull or CilOperation.LoadString;
}
