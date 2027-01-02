// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection.Emit;
using System.Reflection.Metadata;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tasks.ConstantRegexes;

// Follows the constants a method body pushes to the calls that take them, reading the body once in order. A value from a
// field, a local or a call is not a constant here, even where a compiler could prove one.
internal sealed class ConstantCallReader(IRawCilInstructionReader instructions, IHandlerStackReader handlers,
    IInstructionStackEffectReader effects) : IConstantCallReader
{
    private readonly IRawCilInstructionReader _instructions = instructions ?? throw new ArgumentNullException(nameof(instructions));
    private readonly IHandlerStackReader _handlers = handlers ?? throw new ArgumentNullException(nameof(handlers));
    private readonly IInstructionStackEffectReader _effects = effects ?? throw new ArgumentNullException(nameof(effects));

    public ImmutableArray<ConstantCall> Read(MetadataReader metadata, MethodBodyBlock body, IReadOnlySet<int> methods)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(methods);
        var code = new MethodCode(metadata, body.GetILBytes()!);
        var calls = ImmutableArray.CreateBuilder<ConstantCall>();
        var stack = new ConstantStack();
        var arriving = new ArrivingStacks(_handlers.Read(body));
        var reached = true;
        foreach (var instruction in _instructions.Read(code.Bytes))
        {
            Enter(stack, arriving.Take(instruction.Offset), reached);
            var effect = _effects.Read(code, instruction, stack);
            var taken = stack.Pop(effect.Pops);
            stack.Push(effect.Pushes);
            if (instruction.OpCode.FlowControl == FlowControl.Call && instruction.Token is { } method && methods.Contains(method))
                calls.Add(new(instruction.Offset, instruction.OpCode, method, [.. taken]));
            // Only a compiler that jumps back with values on the stack could change constants read above.
            if (stack.Count != 0 && instruction.BranchTargets.Any(target => target <= instruction.Offset))
                return [];
            foreach (var target in instruction.BranchTargets.Distinct())
                arriving.Add(target, stack);
            reached = instruction.OpCode.FlowControl is not (FlowControl.Branch or FlowControl.Return or FlowControl.Throw);
        }
        return calls.ToImmutable();
    }

    private static void Enter(ConstantStack stack, object?[]? arriving, bool reached)
    {
        if (!reached)
            // An instruction only a later branch reaches starts with an empty stack (ECMA-335 III.1.7.5).
            stack.Restore(arriving ?? []);
        else if (arriving is not null)
            stack.Merge(arriving);
    }
}
