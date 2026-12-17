// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow;

/// <summary>Finds the element stores that cannot throw ArrayTypeMismatchException.</summary>
public interface IExactArrayStoreAnalysis
{
    /// <summary>
    /// The offsets of the stelem and stelem.ref instructions whose array's static element type is its actual one on
    /// every path to them. The entry stacks give each reachable instruction's stack; an argument's type is asked for by
    /// its index, counting <c>this</c>.
    /// </summary>
    ImmutableHashSet<int> ExactStores(
        ImmutableArray<CilInstruction> instructions,
        IReadOnlyDictionary<int, ImmutableArray<CliValueKind>> instructionEntryStacks,
        ImmutableArray<CliTypeIdentity> localSignatureTypes,
        Func<int, CliTypeIdentity> argumentType);
}

// A reference store needs the covariant check only because an array can be typed by a base of its element type.
// Verified IL makes the value assignable to the static element type, so when that type is the array's actual element
// type the check cannot fail: the array came from newarr, or its static element type is a sealed class or string.
// RyuJIT skips the same check. A field is read by its type whether the decoder resolved its instance or left its key.
// Emission plans its checks with this analysis and exception discovery asks it which stores need no exception, so a
// program whose every reference store is exact carries no ArrayTypeMismatchException.
public sealed class ExactArrayStoreAnalysis(ITypeDefinitionResolver typeDefinitions, IFieldRepository fields) : IExactArrayStoreAnalysis
{
    // The instructions control never passes from to the next one.
    private static readonly ImmutableHashSet<CilOperation> Terminators =
    [
        CilOperation.Branch, CilOperation.Leave, CilOperation.Return, CilOperation.Throw, CilOperation.Rethrow,
        CilOperation.EndFinally, CilOperation.EndFilter,
    ];
    private static readonly CliTypeIdentity String =
        CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false);
    private readonly ITypeDefinitionResolver _typeDefinitions = typeDefinitions ??
        throw new ArgumentNullException(nameof(typeDefinitions));
    private readonly IFieldRepository _fields = fields ?? throw new ArgumentNullException(nameof(fields));

    public ImmutableHashSet<int> ExactStores(
        ImmutableArray<CilInstruction> instructions,
        IReadOnlyDictionary<int, ImmutableArray<CliValueKind>> instructionEntryStacks,
        ImmutableArray<CliTypeIdentity> localSignatureTypes,
        Func<int, CliTypeIdentity> argumentType)
    {
        ArgumentNullException.ThrowIfNull(instructionEntryStacks);
        ArgumentNullException.ThrowIfNull(argumentType);
        if (!instructions.Any(static instruction =>
                instruction.Operation is CilOperation.StoreArrayElementReference or CilOperation.StoreArrayElement))
        {
            return [];
        }

        // Whether each stack slot holds an array whose element type is exact,
        // on every path to the instruction. Inlined bodies keep the array on
        // the stack across their branches, so the state follows control flow.
        var states = new bool[]?[instructions.Length];
        var indexes = new Dictionary<int, int>(instructions.Length);
        for (var index = 0; index < instructions.Length; index++)
        {
            indexes[instructions[index].Offset] = index;
        }
        var sealedClasses = new Dictionary<CliTypeIdentity, bool>();
        var pending = new Stack<int>();
        states[0] = [];
        pending.Push(0);
        while (pending.TryPop(out var index))
        {
            var instruction = instructions[index];
            var successors = Successors(instruction, index, indexes, instructions.Length);
            if (successors.Count == 0 ||
                !instructionEntryStacks.TryGetValue(instructions[successors[0]].Offset, out var next))
            {
                continue;
            }
            var exact = new List<bool>(states[index]!);
            Transfer(instruction, exact, next.Length, localSignatureTypes, argumentType, sealedClasses);
            foreach (var successor in successors)
            {
                if (!instructionEntryStacks.TryGetValue(instructions[successor].Offset, out var stack) ||
                    stack.Length != exact.Count)
                {
                    continue;
                }
                if (states[successor] is not { } current)
                {
                    states[successor] = [.. exact];
                    pending.Push(successor);
                    continue;
                }
                var changed = false;
                for (var slot = 0; slot < current.Length; slot++)
                {
                    if (current[slot] && !exact[slot])
                    {
                        current[slot] = false;
                        changed = true;
                    }
                }
                if (changed)
                {
                    pending.Push(successor);
                }
            }
        }

        var stores = ImmutableHashSet.CreateBuilder<int>();
        for (var index = 0; index < instructions.Length; index++)
        {
            if (instructions[index].Operation is CilOperation.StoreArrayElementReference or CilOperation.StoreArrayElement &&
                states[index] is { Length: >= 3 } state && state[^3])
            {
                stores.Add(instructions[index].Offset);
            }
        }
        return stores.ToImmutable();
    }

    private void Transfer(
        CilInstruction instruction,
        List<bool> exact,
        int after,
        ImmutableArray<CliTypeIdentity> localSignatureTypes,
        Func<int, CliTypeIdentity> argumentType,
        Dictionary<CliTypeIdentity, bool> sealedClasses)
    {
        if (instruction.Operation == CilOperation.Duplicate && exact.Count != 0)
        {
            exact.Add(exact[^1]);
            return;
        }
        // An instruction leaves the slots below what it pops untouched: an
        // array initializer's stelem.ref leaves the array its dup copied. One
        // whose stack effect is not known (a call) pushes at most one value, so
        // the slots below the next stack's top are ones it left untouched.
        var kept = CilStackEffects.Of(instruction) is { } effect && effect.Pops <= exact.Count &&
            exact.Count - effect.Pops + effect.Pushes == after
                ? exact.Count - effect.Pops
                : Math.Min(exact.Count, Math.Max(after - 1, 0));
        exact.RemoveRange(kept, exact.Count - kept);
        while (exact.Count < after)
        {
            exact.Add(false);
        }
        if (exact.Count != 0 && Produces(instruction, localSignatureTypes, argumentType, sealedClasses))
        {
            exact[^1] = true;
        }
    }

    private static List<int> Successors(
        CilInstruction instruction,
        int index,
        Dictionary<int, int> indexes,
        int count)
    {
        var successors = new List<int>(2);
        if (!Terminators.Contains(instruction.Operation) && index + 1 < count)
        {
            successors.Add(index + 1);
        }
        // A method body's switches are lowered to branches when it is decoded.
        if (instruction.Operand is CilOperand.BranchTarget target)
        {
            successors.Add(indexes[target.Offset]);
        }
        return successors;
    }

    // Whether the instruction pushes an array whose element type is exact.
    private bool Produces(
        CilInstruction instruction,
        ImmutableArray<CliTypeIdentity> localSignatureTypes,
        Func<int, CliTypeIdentity> argumentType,
        Dictionary<CliTypeIdentity, bool> sealedClasses) => instruction.Operation switch
        {
            CilOperation.NewArray => true,
            CilOperation.LoadLocal => HasExactElement(localSignatureTypes[Index(instruction)], sealedClasses),
            CilOperation.LoadArgument => HasExactElement(argumentType(Index(instruction)), sealedClasses),
            CilOperation.LoadField or CilOperation.LoadStaticField => instruction.Operand switch
            {
                CilOperand.FieldInstance field => HasExactElement(field.Value.FieldType, sealedClasses),
                CilOperand.Entity field => HasExactElement(_fields.GetField(field.Key).SignatureType, sealedClasses),
                _ => throw new InvalidOperationException($"The field load at {instruction.Offset} has no field operand."),
            },
            _ => false,
        };

    private bool HasExactElement(CliTypeIdentity type, Dictionary<CliTypeIdentity, bool> sealedClasses)
    {
        if (type.Shape != CliTypeShape.SzArray || type.ElementType is not { IsValueType: false } element)
        {
            return false;
        }
        if (element.Equals(String))
        {
            return true;
        }
        if (element.Shape is not (CliTypeShape.Named or CliTypeShape.GenericInstantiation) ||
            element.ContainsGenericParameters)
        {
            return false;
        }
        if (!sealedClasses.TryGetValue(element, out var exact))
        {
            var definition = _typeDefinitions.ResolveTypeIdentity(element);
            exact = definition.IsSealed && !definition.IsInterface;
            sealedClasses.Add(element, exact);
        }
        return exact;
    }

    private static int Index(CilInstruction instruction) => ((CilOperand.Index)instruction.Operand).Value;
}
