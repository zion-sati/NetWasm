// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Stacks;

// For the values the runtime async lowering spills across an await: each instruction's pops removed and its push typed, each
// slot joined where paths meet.
internal sealed class CilStackTypeResolver : ICilStackTypeResolver
{
    private static readonly CliTypeIdentity Object = CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference);

    private readonly ICilStackDepthReader _depths;
    private readonly IPushedTypeReader _pushed;
    private readonly IStackTypeJoiner _joiner;

    public CilStackTypeResolver(
        ICilStackDepthReader depths,
        IPushedTypeReader pushed,
        IStackTypeJoiner joiner)
    {
        _depths = depths ?? throw new ArgumentNullException(nameof(depths));
        _pushed = pushed ?? throw new ArgumentNullException(nameof(pushed));
        _joiner = joiner ?? throw new ArgumentNullException(nameof(joiner));
    }

    public IReadOnlyDictionary<int, ImmutableArray<CliTypeIdentity?>>? Resolve(MethodInstanceModel method, CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(body);
        if (_depths.Read(body) is null) return null;
        var positions = body.Instructions.Select((instruction, index) => (instruction.Offset, index))
            .ToDictionary(item => item.Offset, item => item.index);
        var stacks = new Dictionary<int, ImmutableArray<CliTypeIdentity?>>();
        var work = new Stack<int>();
        void Reach(int offset, ImmutableArray<CliTypeIdentity?> stack)
        {
            if (stacks.TryGetValue(offset, out var known))
            {
                var merged = known.Zip(stack, _joiner.Join).ToImmutableArray();
                if (merged.SequenceEqual(known)) return;
                stack = merged;
            }
            stacks[offset] = stack;
            work.Push(offset);
        }
        if (body.Instructions.IsEmpty) return stacks;
        Reach(body.Instructions[0].Offset, []);
        foreach (var region in body.ExceptionRegions)
        {
            ImmutableArray<CliTypeIdentity?> exception = region.Kind is CilExceptionRegionKind.Catch or CilExceptionRegionKind.Filter
                ? [region.CatchTypeIdentity ?? Object]
                : [];
            Reach(region.HandlerOffset, exception);
            if (region.FilterOffset is { } filter) Reach(filter, [Object]);
        }
        while (work.Count != 0)
        {
            var offset = work.Pop();
            var instruction = body.Instructions[positions[offset]];
            var before = stacks[offset];
            var after = Apply(method, body, instruction, before);
            switch (instruction.Operation)
            {
                case CilOperation.Leave:
                    Reach(((CilOperand.BranchTarget)instruction.Operand).Offset, []);
                    continue;
                case CilOperation.Branch:
                    Reach(((CilOperand.BranchTarget)instruction.Operand).Offset, after);
                    continue;
                case CilOperation.Return or CilOperation.Throw or CilOperation.Rethrow or CilOperation.EndFinally or
                    CilOperation.EndFilter:
                    continue;
            }
            if (instruction.Operand is CilOperand.BranchTarget target) Reach(target.Offset, after);
            Reach(instruction.NextOffset, after);
        }
        return stacks;
    }

    // The stack after the instruction: its pops removed and its pushes typed.
    private ImmutableArray<CliTypeIdentity?> Apply(MethodInstanceModel method, CilMethodBody body,
        CilInstruction instruction, ImmutableArray<CliTypeIdentity?> before)
    {
        // The depths have already accepted the body, so every operation here has an effect.
        var (pops, pushes) = CilWalkEffects.Of(instruction, before.Length)!.Value;
        var popped = before[(before.Length - pops)..];
        var kept = before[..(before.Length - pops)];
        if (pushes == 0) return kept;
        if (instruction.Operation == CilOperation.Duplicate) return [.. kept, popped[0], popped[0]];
        return [.. kept, _pushed.Read(method, body, instruction, popped)];
    }
}
