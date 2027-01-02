// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System;
using NetWasm.Compiler.Analysis.Constants.StructParameters;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;

internal sealed class ConstantArgumentSpecializer(
    IReliedArgumentFinder relied,
    IStoredParameterLoadFinder storedLoads,
    IParameterSwitchPruner switches,
    IParameterNullTestDecider nullTests,
    IParameterTypeReadFinder typeReads,
    ISpanLengthReadFinder spans,
    IDefaultStructReadFinder structs,
    IMethodSpecializer rewrites) : IConstantArgumentSpecializer
{
    private readonly IReliedArgumentFinder _relied = relied ?? throw new ArgumentNullException(nameof(relied));
    private readonly IStoredParameterLoadFinder _storedLoads = storedLoads ?? throw new ArgumentNullException(nameof(storedLoads));
    private readonly IParameterSwitchPruner _switches = switches ?? throw new ArgumentNullException(nameof(switches));
    private readonly IParameterNullTestDecider _nullTests = nullTests ?? throw new ArgumentNullException(nameof(nullTests));
    private readonly IParameterTypeReadFinder _typeReads = typeReads ?? throw new ArgumentNullException(nameof(typeReads));
    private readonly ISpanLengthReadFinder _spans = spans ?? throw new ArgumentNullException(nameof(spans));
    private readonly IDefaultStructReadFinder _structs = structs ?? throw new ArgumentNullException(nameof(structs));
    private readonly IMethodSpecializer _rewrites = rewrites ?? throw new ArgumentNullException(nameof(rewrites));

    public ConstantSpecialization? Specialize(ManagedMethodBody method, HashSet<ScalarConstant>?[] inputs)
    {
        var receiver = method.Method.FirstParameterArgument;
        var instructions = method.Body.Instructions;
        var relied = _relied.Find(method, inputs);
        var values = relied.Values;
        // A parameter the method stores to holds its callers' constant only until a store: the loads no store reaches
        // read it (`comparer ??= Comparer<T>.Default` tests the caller's value, then the stored one is read). Everything
        // else that reads the whole parameter (switches, null tests, span reads) leaves it alone.
        var entered = _storedLoads.Find(method, values, relied.Stored);
        var structs = _structs.Find(method, receiver, Known(values));
        foreach (var argument in relied.Stored) values[argument - receiver] = null;
        var known = Known(values);
        var pruned = _switches.Prune(instructions, receiver, values);
        var tested = _nullTests.Decide(instructions, receiver, known);
        var types = _typeReads.Find(instructions, receiver, known);
        var spans = _spans.Find(instructions, receiver, known);
        // Every argument no caller passes null is non-null to the null-check proofs, whether the method tests it or
        // dereferences it.
        var nonNull = method.Body.NonNullArguments.Union(Enumerable.Range(0, known.Length)
            .Where(index => known[index] is ScalarConstant.NonNull).Select(index => index + receiver));

        ImmutableArray<CilInstruction>.Builder? replaced = null;
        for (var position = 0; position < instructions.Length; position++)
        {
            var instruction = instructions[position];
            var replacement = Replacement(method, instruction, receiver, known) ??
                (entered.Loads.Contains(instruction.Offset) ? Replacement(method, instruction, receiver, entered.Known) : null) ??
                spans.GetValueOrDefault(position) ?? structs.GetValueOrDefault(position) ??
                pruned.GetValueOrDefault(position) ?? tested.GetValueOrDefault(position) ??
                types.Replacements.GetValueOrDefault(position);
            if (replacement is null)
            {
                replaced?.Add(instruction);
                continue;
            }
            if (replaced is null)
            {
                replaced = ImmutableArray.CreateBuilder<CilInstruction>(instructions.Length);
                replaced.AddRange(instructions, position);
            }
            replaced.Add(replacement);
        }
        var rewritten = replaced is null ? instructions : replaced.MoveToImmutable();
        if (replaced is null && nonNull.Count == method.Body.NonNullArguments.Count) return null;
        var body = method.Body with { Instructions = rewritten, NonNullArguments = nonNull };
        // Only a GetType() given the class relies on it: every other rewrite holds for any object that is not null.
        return new(_rewrites.Rewrite(body), [.. relied.Relied.Select((set, parameter) =>
            set is null || types.Parameters.Contains(parameter) ? set : ArgumentFacts.WithoutTypes(set))]);
    }

    // A parameter every caller passes the same constant is that constant.
    private static ScalarConstant?[] Known(HashSet<ScalarConstant>?[] values) =>
        [.. values.Select(static set => set is { Count: 1 } ? set.Single() : null)];

    private static CilInstruction? Replacement(ManagedMethodBody method, CilInstruction instruction, int receiver, ScalarConstant?[] known)
    {
        if (instruction is not { Operation: CilOperation.LoadArgument, Operand: CilOperand.Index index } ||
            (uint)(index.Value - receiver) >= (uint)known.Length || known[index.Value - receiver] is not { } constant) return null;
        var kind = method.Method.Signature.ParameterTypes[index.Value - receiver];
        if (constant is ScalarConstant.Int32 integer && kind == CliValueKind.I4)
        {
            return instruction with { Operation = CilOperation.LoadInt32, Operand = new CilOperand.ConstantI4(integer.Value) };
        }
        if (constant is ScalarConstant.Null && kind == CliValueKind.ManagedReference)
        {
            return instruction with { Operation = CilOperation.LoadNull, Operand = new CilOperand.None() };
        }
        return null;
    }
}
