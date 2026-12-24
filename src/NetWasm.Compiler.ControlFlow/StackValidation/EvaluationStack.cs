// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.StackValidation;

// The evaluation stack while a block's instructions run on it, one after the other: the kinds of its values, the
// instruction now running, and where one of its operands was coerced.
internal sealed class EvaluationStack(
    CilMethodBody body,
    CilInstruction instruction,
    ImmutableArray<CliValueKind> entry,
    List<ImplicitCoercion> coercions)
{
    private readonly List<CliValueKind> _values = [.. entry];

    public CilMethodBody Body { get; } = body;

    public CilInstruction Instruction { get; set; } = instruction;

    public int Count => _values.Count;

    internal void Push(CliValueKind value) => _values.Add(value);

    internal CliValueKind Peek() => _values.Count == 0 ? throw Invalid("evaluation stack underflow") : _values[^1];

    internal CliValueKind Pop()
    {
        var value = Peek();
        _values.RemoveAt(_values.Count - 1);
        return value;
    }

    // A value of one of the kinds; the message names what else is invalid.
    internal CliValueKind Pop(StackKinds kinds, string message)
    {
        var value = Pop();
        return kinds.Holds(value) ? value : throw Invalid(message);
    }

    internal void Clear() => _values.Clear();

    // Records that the instruction takes the value at an index of its entry stack as another kind.
    internal void Coerce(int index, CliValueKind from, CliValueKind to) => coercions.Add(new(Instruction.Offset, index, from, to));

    internal ImmutableArray<CliValueKind> Share() => StackShapes.Share(_values);

    internal CompilerException Invalid(string message) => new(new CompilerDiagnostic(
        DiagnosticCode.InvalidCil, message, Body.Method.Name, Instruction.Offset));
}
