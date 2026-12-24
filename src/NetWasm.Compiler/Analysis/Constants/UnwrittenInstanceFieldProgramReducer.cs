// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.Constants;

// An instance field no reachable code writes, of an object IL alone builds (IInstanceFieldDefaults), holds its default
// in every object, so a read of it folds to that default and the code it decides folds: Encoding.UTF8 never runs
// UTF8Encoding's two-argument constructor, the only writer of _isThrowException, so SetDefaultFallbacks keeps only the
// replacement fallback, and the exception fallback with its message formatting is not part of the program. A read
// through `this` in an instance method of a class, which is never null, drops its load (the load is no branch target,
// and the method never stores to or takes the address of its `this`); a read through any other receiver, as an inlined
// getter's, keeps its load, so a null receiver still throws NullReferenceException, and only its value is the default.
// A field of a struct is left alone: a struct is written whole without its fields being named. Writes count per generic instantiation (InstantiationFieldWrites): List<T>'s count reads 0 in a list type
// nothing adds to, as System.Text.Json's derived types when no type declares one.
internal sealed class UnwrittenInstanceFieldProgramReducer(
    IInstantiationFieldWriteCollector writes,
    IFieldRepository fields,
    ITypeIdentityResolver typeIdentities,
    ITypeDefinitionResolver typeDefinitions,
    IInstanceFieldDefaults defaults,
    IMethodSpecializer rewrites,
    IControlTargetFinder targets) : IReachableProgramReducer
{
    private readonly IInstantiationFieldWriteCollector _writes = writes ?? throw new ArgumentNullException(nameof(writes));
    private readonly IFieldRepository _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly ITypeIdentityResolver _typeIdentities = typeIdentities ?? throw new ArgumentNullException(nameof(typeIdentities));
    private readonly ITypeDefinitionResolver _typeDefinitions = typeDefinitions ?? throw new ArgumentNullException(nameof(typeDefinitions));
    private readonly IInstanceFieldDefaults _defaults = defaults ?? throw new ArgumentNullException(nameof(defaults));
    private readonly IMethodSpecializer _rewrites = rewrites ?? throw new ArgumentNullException(nameof(rewrites));
    private readonly IControlTargetFinder _targets = targets ?? throw new ArgumentNullException(nameof(targets));

    public ImmutableDictionary<string, CilMethodBody> Reduce(ReachableProgram program, ReachabilityRoots roots)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(roots);
        var written = _writes.Collect(program, roots);
        var result = ImmutableDictionary.CreateBuilder<string, CilMethodBody>(StringComparer.Ordinal);
        foreach (var method in program.Methods.Values.Concat(program.ConstructedMethods.Values)
            .DistinctBy(body => body.Method.CanonicalName))
        {
            var definition = method.Method.Definition;
            var instructions = method.Body.Instructions;
            var thisIsTheReceiver = !definition.IsStatic && !ReplacesThis(instructions) && !IsValueType(definition.DeclaringType);
            IReadOnlySet<int>? entered = null;
            List<CilInstruction>[]? replacements = null;
            for (var index = 0; index < instructions.Length; index++)
            {
                // A load whose value is dropped (as this rewrite leaves one it kept) has nothing to fold.
                if (instructions[index].Operation != CilOperation.LoadField ||
                    (index + 1 < instructions.Length && instructions[index + 1].Operation == CilOperation.Pop))
                {
                    continue;
                }

                var field = _fields.GetField(CilOperands.FieldKey(instructions[index].Operand));
                if (written.Writes(field.Key, instructions[index].Operand) || _defaults.Default(field) is not { } constant ||
                    IsValueType(field.DeclaringType))
                {
                    continue;
                }

                var throughThis = thisIsTheReceiver && index > 0 &&
                    instructions[index - 1] is { Operation: CilOperation.LoadArgument, Operand: CilOperand.Index { Value: 0 } } &&
                    !(entered ??= _targets.Find(method.Body)).Contains(instructions[index].Offset);
                var pop = StaticFieldConstantLoads.Instruction(CilOperation.Pop, new CilOperand.None());
                replacements ??= [.. instructions.Select(original => new List<CilInstruction> { original })];
                replacements[index] = throughThis ? [pop, constant] : [instructions[index], pop, constant];
            }

            if (replacements is not null)
            {
                result.Add(method.Method.CanonicalName, _rewrites.Rewrite(RenumberedInstructions.Splice(method.Body, replacements)));
            }
        }

        return result.ToImmutable();
    }

    // A struct's fields are written whole (initobj, a copy, a store through its address) without naming them.
    private bool IsValueType(EntityKey type) =>
        _typeDefinitions.ResolveTypeIdentity(_typeIdentities.GetTypeIdentity(type)).IsValueType;

    // Whether the method may change what its argument 0 holds, so a load of it need not be the object it was called on.
    private static bool ReplacesThis(ImmutableArray<CilInstruction> instructions) =>
        instructions.Any(instruction => instruction is
        {
            Operation: CilOperation.StoreArgument or CilOperation.LoadArgumentAddress, Operand: CilOperand.Index { Value: 0 },
        });
}
