// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace NetWasm.FastEdits.Rewriting;

/// <summary>Gives a method the body and the lines of the same method in another assembly.</summary>
internal sealed class MethodBodyCopier(ReferenceMapper references)
{
    public void Copy(MethodDefinition from, MethodDefinition into)
    {
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(into);
        var (source, body) = (from.Body, new MethodBody(into) { InitLocals = from.Body.InitLocals });
        foreach (var variable in source.Variables) body.Variables.Add(new VariableDefinition(references.Map(variable.VariableType)));
        var copies = new Dictionary<Instruction, Instruction>();
        foreach (var instruction in source.Instructions)
        {
            var copy = Instruction.Create(OpCodes.Nop);
            copy.OpCode = instruction.OpCode;
            copies[instruction] = copy;
            body.Instructions.Add(copy);
        }
        foreach (var (instruction, copy) in copies) copy.Operand = Map(instruction.Operand, copies, body);
        foreach (var handler in source.ExceptionHandlers)
        {
            body.ExceptionHandlers.Add(new ExceptionHandler(handler.HandlerType)
            {
                CatchType = handler.CatchType is { } type ? references.Map(type) : null,
                TryStart = At(handler.TryStart),
                TryEnd = At(handler.TryEnd),
                HandlerStart = At(handler.HandlerStart),
                HandlerEnd = At(handler.HandlerEnd),
                FilterStart = At(handler.FilterStart),
            });
        }
        into.Body = body;
        CopyLines(from, into, copies);

        // The end of the method has no instruction.
        Instruction? At(Instruction? instruction) => instruction is null ? null : copies[instruction];
    }

    private object? Map(object? operand, Dictionary<Instruction, Instruction> copies, MethodBody body) => operand switch
    {
        Instruction target => copies[target],
        Instruction[] targets => targets.Select(target => copies[target]).ToArray(),
        VariableDefinition variable => body.Variables[variable.Index],
        ParameterDefinition parameter => body.Method.Parameters[parameter.Index],
        TypeReference type => references.Map(type),
        MethodReference method => references.Map(method),
        FieldReference field => references.Map(field),
        CallSite => throw new BuildNeededException($"{body.Method.FullName} calls a function pointer."),
        // A number, a text or nothing.
        _ => operand,
    };

    private static void CopyLines(MethodDefinition from, MethodDefinition into, Dictionary<Instruction, Instruction> copies)
    {
        var lines = into.DebugInformation;
        // Names of locals and the places where an async method waits belong to the old body. Nothing in the build reads them.
        lines.Scope = null;
        lines.CustomDebugInformations.Clear();
        lines.SequencePoints.Clear();
        var instructions = from.Body.Instructions.ToDictionary(static instruction => instruction.Offset);
        foreach (var point in from.DebugInformation.SequencePoints)
        {
            lines.SequencePoints.Add(new SequencePoint(copies[instructions[point.Offset]], point.Document)
            {
                StartLine = point.StartLine,
                StartColumn = point.StartColumn,
                EndLine = point.EndLine,
                EndColumn = point.EndColumn,
            });
        }
    }
}
