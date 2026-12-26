// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Reductions;

// Compares the metadata references of two bodies, each with the instruction that makes it: a new callee, call site,
// field access, allocation or type test could reach code, or make a use, that the program's facts did not see.
// Two rewrites name something else and reach no more than before, so they count as the instruction they replace: an
// object's type once its class is known, where the program allocates that class, and a static field's address popped at
// once, which only runs the static constructor the field's load ran.
internal sealed class NewReferenceDetector : INewReferenceDetector
{
    private const string ObjectType = "object type";

    public bool Detect(CilMethodBody original, CilMethodBody changed, IReadOnlySet<CliTypeIdentity> allocatedTypes)
    {
        ArgumentNullException.ThrowIfNull(original);
        ArgumentNullException.ThrowIfNull(changed);
        ArgumentNullException.ThrowIfNull(allocatedTypes);
        var available = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var reference in References(original.Instructions, allocatedTypes))
        {
            available[reference] = available.GetValueOrDefault(reference) + 1;
        }
        foreach (var reference in References(changed.Instructions, allocatedTypes))
        {
            if (!available.TryGetValue(reference, out var count) || count == 0) return true;
            available[reference] = count - 1;
        }
        return false;
    }

    private static IEnumerable<string> References(ImmutableArray<CilInstruction> instructions, IReadOnlySet<CliTypeIdentity> allocatedTypes)
    {
        for (var index = 0; index < instructions.Length; index++)
        {
            var instruction = instructions[index];
            if (IsObjectType(instruction, allocatedTypes))
            {
                yield return ObjectType;
            }
            else if (Target(instruction.Operand) is { } target)
            {
                var operation = IsPoppedAddress(instructions, index) ? CilOperation.LoadStaticField : instruction.Operation;
                yield return string.Concat(((int)operation).ToString(CultureInfo.InvariantCulture), " ", target);
            }
        }
    }

    private static bool IsObjectType(CilInstruction instruction, IReadOnlySet<CliTypeIdentity> allocatedTypes) =>
        instruction.Operation == CilOperation.GetObjectType &&
        (instruction.Operand is CilOperand.None || instruction.Operand is CilOperand.ExactType exact && allocatedTypes.Contains(exact.Value));

    // Valid IL never ends a method on an address, so an instruction follows.
    private static bool IsPoppedAddress(ImmutableArray<CilInstruction> instructions, int index) =>
        instructions[index].Operation == CilOperation.LoadStaticFieldAddress && instructions[index + 1].Operation == CilOperation.Pop;

    // What an operand names that reachability follows; constants, locals, branch targets and strings reach nothing.
    private static string? Target(CilOperand? operand) => operand switch
    {
        CilOperand.MethodInstance method => "m " + method.Value.CanonicalName,
        CilOperand.FieldInstance field => "f " + field.Value.CanonicalName,
        CilOperand.TypeIdentity type => "t " + type.Value.CanonicalName,
        CilOperand.ExactType type => "x " + type.Value.CanonicalName,
        CilOperand.ArrayInitializerData data => "a " + data.Field.CanonicalName,
        CilOperand.Entity entity => "e " + entity.Key,
        _ => null,
    };
}
