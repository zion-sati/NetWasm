// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Analysis.Loops.Elementwise.ElementwiseCil;

namespace NetWasm.Compiler.Analysis.Loops.Conditional.TopTested;

internal sealed class InvariantFieldLoads(ImmutableArray<CliValueKind> methodLocals, int nextLocal, IFieldRepository repository)
    : IInvariantFieldLoads
{
    private readonly IFieldRepository _repository = repository ?? throw new ArgumentNullException(nameof(repository));
    private readonly Dictionary<(int Source, CilOperand Field), int> _fields = [];
    private readonly HashSet<int> _objects = [];

    public FieldLoadReplacement? Replace(ImmutableArray<CilInstruction> code)
    {
        var replaced = ImmutableArray.CreateBuilder<CilInstruction>();
        var loads = ImmutableArray.CreateBuilder<CilInstruction>();
        var locals = ImmutableArray.CreateBuilder<CliTypeIdentity>();
        // The values the code has pushed and not taken yet. Code that takes one from before it, as what follows i in `i + 1 < n`
        // does, computes nothing by itself.
        var values = 0;
        for (var index = 0; index < code.Length; index++)
        {
            var instruction = code[index];
            var taken = instruction.Operation switch
            {
                CilOperation.Add or CilOperation.Subtract => 2,
                CilOperation.ConvertInt32 => 1,
                _ => 0,
            };
            if (values < taken) return null;
            values += 1 - taken;
            switch (instruction.Operation)
            {
                case CilOperation.LoadLocal when index + 1 < code.Length &&
                    code[index + 1].Operation == CilOperation.LoadField &&
                    FieldOperand.Describe(code[index + 1].Operand, _repository) is { } field &&
                    instruction.Operand is CilOperand.Index { Value: var source } && methodLocals[source] == CliValueKind.ManagedReference:
                    index++;
                    if (!_fields.TryGetValue((source, code[index].Operand), out var local))
                    {
                        // One local a field, in the order they are first read.
                        local = nextLocal + _fields.Count;
                        _fields.Add((source, code[index].Operand), local);
                        locals.Add(field.Type);
                        Require(instruction, source);
                        loads.Add(Copy(instruction));
                        loads.Add(Copy(code[index]));
                        loads.Add(Instruction(CilOperation.StoreLocal, new CilOperand.Index(local)));
                    }
                    replaced.Add(Instruction(CilOperation.LoadLocal, new CilOperand.Index(local)));
                    break;
                case CilOperation.LoadLocal when index + 1 < code.Length && code[index + 1].Operation == CilOperation.LoadArrayLength:
                    Require(instruction, ((CilOperand.Index)instruction.Operand).Value);
                    replaced.Add(instruction);
                    replaced.Add(code[++index]);
                    break;
                case CilOperation.LoadLocal or CilOperation.LoadArgument or CilOperation.LoadInt32 or CilOperation.LoadInt64 or
                    CilOperation.ConvertInt32 or CilOperation.Add or CilOperation.Subtract:
                    replaced.Add(instruction);
                    break;
                default:
                    return null;
            }
        }
        return new FieldLoadReplacement(replaced.ToImmutable(), loads.ToImmutable(), locals.ToImmutable());

        // The loop itself runs, and throws, where a local it reads through is null.
        void Require(CilInstruction load, int source)
        {
            if (!_objects.Add(source)) return;
            loads.Add(Copy(load));
            loads.Add(Instruction(CilOperation.BranchIfFalse, LoopPreparation.Failure));
        }
    }
}
