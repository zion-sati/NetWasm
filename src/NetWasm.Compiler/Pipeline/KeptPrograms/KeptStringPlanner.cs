// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

/// <summary>
/// Adds the strings the edited methods load now, and drops those they loaded before that no other method does. Reflection may
/// name a member with a string too, and a comparison with typeof may hold back the code that loads one: whether the program
/// has such a string only a full compile decides.
/// </summary>
internal sealed class KeptStringPlanner : IKeptStringPlanner
{
    public CutoffFinding<ImmutableHashSet<string>> Plan(ReachableProgram program, EditedMethods edited)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(edited);
        var names = edited.Methods.Select(static method => method.Method.CanonicalName).ToHashSet(StringComparer.Ordinal);
        var loaded = edited.Methods.SelectMany(static method => method.Instructions.Strings).ToHashSet(StringComparer.Ordinal);
        var bodies = program.Methods.Values.Concat(program.ConstructedMethods.Values).ToArray();
        var removed = bodies.Where(body => names.Contains(body.Method.CanonicalName)).SelectMany(Strings).ToHashSet(StringComparer.Ordinal);
        removed.ExceptWith(loaded);
        if (removed.Count == 0) return program.StringLiterals.Union(loaded);

        if (MemberNames(program).FirstOrDefault(removed.Contains) is { } name)
            return CutoffFinding<ImmutableHashSet<string>>.Blocked($"the string \"{name}\" an edit removed is a member's name too");
        var held = new HashSet<string>(StringComparer.Ordinal);
        foreach (var body in bodies.Where(body => !names.Contains(body.Method.CanonicalName)))
        {
            foreach (var text in Strings(body).Where(removed.Contains))
            {
                if (body.Facts.StaticTypeObjects.IsEmpty) held.Add(text);
                else if (!held.Contains(text)) return CutoffFinding<ImmutableHashSet<string>>.Blocked($"{body.Method.CanonicalName} may load the string \"{text}\" an edit removed");
            }
        }
        removed.ExceptWith(held);
        return program.StringLiterals.Except(removed).Union(loaded);
    }

    private static IEnumerable<string> Strings(ManagedMethodBody body) =>
        body.Facts.Instructions.Select(static instruction => (instruction.Operand as CilOperand.UserString)?.Value).OfType<string>();

    private static IEnumerable<string> MemberNames(ReachableProgram program) =>
        program.MethodDescriptors.Values.Select(static method => method.Definition.Name)
            .Concat(program.FieldDescriptors.Values.Select(static field => field.Definition.Name))
            .Concat(program.PropertyDescriptors.Values.Select(static property => property.Definition.Name));
}
