// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.StateMachines;

// Where the result goes to one of the machine's fields (`ldarg.0; ldloca awaiter; call GetResult; stfld`, a hoisted
// local's or a spill's) and the field access stays, the Await's value would come before the address the store takes, so
// that await goes through its awaiter, which keeps the order; where the access becomes a local's, its address goes and
// the order does not matter.
internal sealed class KnownAwaitableReader : IKnownAwaitableReader
{
    private const string Services = "System.Runtime.CompilerServices.";

    // By the definition that declares GetAwaiter, whether it is a struct (Roslyn then calls GetAwaiter on a temporary's
    // address).
    private static readonly Dictionary<string, bool> Awaitables = new(StringComparer.Ordinal)
    {
        ["System.Threading.Tasks.Task"] = false,
        ["System.Threading.Tasks.Task`1"] = false,
        ["System.Threading.Tasks.ValueTask"] = true,
        ["System.Threading.Tasks.ValueTask`1"] = true,
        [Services + "ConfiguredTaskAwaitable"] = true,
        [Services + "ConfiguredTaskAwaitable`1"] = true,
        [Services + "ConfiguredValueTaskAwaitable"] = true,
        [Services + "ConfiguredValueTaskAwaitable`1"] = true,
    };

    public KnownAwaitable? Read(ImmutableArray<CilInstruction> instructions, AwaitSuspension suspension, bool[] temporaries, bool fieldsStay)
    {
        ArgumentNullException.ThrowIfNull(temporaries);
        var (start, awaiter, resumeEnd, getResult) = suspension;
        if (getResult != resumeEnd && fieldsStay || start < 5 ||
            instructions[start - 4] is not { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var stored } } ||
            stored != awaiter ||
            instructions[start - 5] is not
            {
                Operation: CilOperation.Call or CilOperation.CallVirtual,
                Operand: CilOperand.MethodInstance { Value: { Definition.Name: "GetAwaiter", DeclaringType: var type } },
            } ||
            DefinitionName(type) is not { } name ||
            !Awaitables.TryGetValue(name, out var isStruct))
        {
            return null;
        }
        var first = start - 5;
        if (!isStruct) return new(first, type);
        // `stloc v; ldloca v; call GetAwaiter`, v only ever stored and its address taken right after.
        return first >= 2 &&
            instructions[first - 1] is { Operation: CilOperation.LoadLocalAddress, Operand: CilOperand.Index { Value: var temporary } } &&
            instructions[first - 2] is { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var spilled } } &&
            spilled == temporary && temporaries[temporary]
                ? new(first - 2, type)
                : null;
    }

    private static string? DefinitionName(CliTypeIdentity type) =>
        type.Shape == CliTypeShape.GenericInstantiation ? type.ElementType!.FullName : type.FullName;
}
