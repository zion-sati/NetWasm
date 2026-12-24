// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

internal interface INeverNullFieldCandidateFinder
{
    // The reference fields the bodies load that pass every test of a field that holds no null but the constructors' and
    // the stores' (NeverNullFieldFinder), by definition, in the order the bodies first load them.
    IReadOnlyDictionary<EntityKey, FieldDefinitionModel> Find(ReachableProgram program, IReadOnlyList<ManagedMethodBody> bodies);
}

// A candidate holds a reference, is no literal, has no address taken (ldflda or ldsflda; one popped at once, the
// class-initialization check the compiler places, writes nothing) and no descriptor reflection could set it through. A
// static one is not written by the runtime. An instance one has a default only IL sets (IInstanceFieldDefaults), and its
// type is no type of an object made without its constructor or finalized (a finalizer can see an object whose
// constructor threw), nor a base type of one, nor a type the compiler or runtime builds without IL
// (IBuiltWithoutILBaseTypes).
//
// Cost: one pass over the instructions, and one walk up each unconstructed type's chain, stopping at a type already met.
internal sealed class NeverNullFieldCandidateFinder(
    IFieldRepository fields,
    IInstanceFieldDefaults defaults,
    IRuntimeWrittenFields runtimeFields,
    IBuiltWithoutILBaseTypes builtWithoutIL,
    IBaseTypeChainReader chains) : INeverNullFieldCandidateFinder
{
    private readonly IFieldRepository _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly IInstanceFieldDefaults _defaults = defaults ?? throw new ArgumentNullException(nameof(defaults));
    private readonly IRuntimeWrittenFields _runtimeFields = runtimeFields ?? throw new ArgumentNullException(nameof(runtimeFields));
    private readonly IBuiltWithoutILBaseTypes _builtWithoutIL = builtWithoutIL ?? throw new ArgumentNullException(nameof(builtWithoutIL));
    private readonly IBaseTypeChainReader _chains = chains ?? throw new ArgumentNullException(nameof(chains));

    public IReadOnlyDictionary<EntityKey, FieldDefinitionModel> Find(ReachableProgram program, IReadOnlyList<ManagedMethodBody> bodies)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(bodies);
        var loaded = new Dictionary<EntityKey, FieldDefinitionModel>();
        var addressed = new HashSet<EntityKey>();
        foreach (var body in bodies)
        {
            var instructions = body.ControlFlow.Graph.MethodBody.Instructions;
            for (var index = 0; index < instructions.Length; index++)
            {
                var instruction = instructions[index];
                switch (instruction.Operation)
                {
                    case CilOperation.LoadField or CilOperation.LoadStaticField:
                        var key = CilOperands.FieldKey(instruction.Operand);
                        if (!loaded.ContainsKey(key)) loaded.Add(key, _fields.GetField(key));
                        break;
                    // An address popped at once, the class-initialization check the compiler places, writes nothing.
                    case CilOperation.LoadFieldAddress or CilOperation.LoadStaticFieldAddress
                        when index + 1 < instructions.Length && instructions[index + 1].Operation == CilOperation.Pop:
                        break;
                    case CilOperation.LoadFieldAddress or CilOperation.LoadStaticFieldAddress:
                        addressed.Add(CilOperands.FieldKey(instruction.Operand));
                        break;
                }
            }
        }
        var reflected = program.FieldDescriptors.Values.Select(static field => field.Definition.Key).ToHashSet();
        // The types an object made without a constructor, or finalized after its constructor threw, has the fields of.
        var unconstructed = new HashSet<EntityKey>();
        foreach (var type in program.UninitializedObjectTypes) AddChain(unconstructed, type);
        foreach (var type in program.Finalizers.Keys) AddChain(unconstructed, type);
        return loaded.Where(pair => pair.Value.FieldType == CliValueKind.ManagedReference && !pair.Value.IsLiteral &&
                !addressed.Contains(pair.Key) && !reflected.Contains(pair.Key) &&
                (pair.Value.IsStatic
                    ? !_runtimeFields.IsWritten(pair.Value)
                    : _defaults.Default(pair.Value) is not null && !unconstructed.Contains(pair.Value.DeclaringType) &&
                      !_builtWithoutIL.Contains(pair.Value.DeclaringType)))
            .ToDictionary(static pair => pair.Key, static pair => pair.Value);
    }

    private void AddChain(HashSet<EntityKey> types, CliTypeIdentity type)
    {
        foreach (var key in _chains.Read(type))
        {
            if (!types.Add(key)) return;
        }
    }
}
