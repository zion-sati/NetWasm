// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// `value.Equals(other)` on an enum compiles to box, constrained and a callvirt
// of Object.Equals(object), so every comparison allocates the boxed argument,
// as EnumEqualityComparer<T>.Equals does for each Dictionary key or tuple
// field. The argument is a value of the receiver's own enum type, so
// Enum.Equals reduces to comparing the two underlying values: the argument
// waits in a local while the receiver's value is loaded through its address.
// CoreCLR compares enum values the same way, with an intrinsic.
internal sealed class EnumEqualsCallRewriter(
    ITypeDefinitionResolver typeDefinitions,
    ICalledMethodResolver calledMethods,
    ISymbolFormatter symbols,
    INonFallthroughEntryFinder entries,
    bool enabled) : IMethodRewriteRule
{
    private readonly ITypeDefinitionResolver _typeDefinitions = typeDefinitions ??
        throw new ArgumentNullException(nameof(typeDefinitions));
    private readonly ICalledMethodResolver _calledMethods = calledMethods ??
        throw new ArgumentNullException(nameof(calledMethods));
    private readonly ISymbolFormatter _symbols = symbols ?? throw new ArgumentNullException(nameof(symbols));
    private readonly INonFallthroughEntryFinder _entries = entries ?? throw new ArgumentNullException(nameof(entries));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (!enabled) return body;
        IReadOnlySet<int>? entries = null;
        var sites = new List<(int Box, CliTypeIdentity Type)>();
        for (var index = 0; index + 2 < body.Instructions.Length; index++)
        {
            if (body.Instructions[index] is not { Operation: CilOperation.Box, Operand: CilOperand.TypeIdentity { Value: var type } } ||
                body.Instructions[index + 1] is not
                {
                    Operation: CilOperation.Constrained,
                    Operand: CilOperand.TypeIdentity { Value: var constrained },
                } ||
                !constrained.Equals(type) ||
                body.Instructions[index + 2].Operation != CilOperation.CallVirtual ||
                !IsEnum(type) ||
                !IsObjectEquals(body.Instructions[index + 2]))
            {
                continue;
            }
            entries ??= _entries.Find(body);
            if (entries.Contains(body.Instructions[index + 1].Offset) || entries.Contains(body.Instructions[index + 2].Offset))
            {
                continue;
            }
            sites.Add((index, type));
        }
        return sites.Count == 0 ? body : Splice(body, sites);
    }

    private bool IsEnum(CliTypeIdentity type) =>
        type.IsValueType && !type.ContainsGenericParameters &&
        type.Shape is CliTypeShape.Named or CliTypeShape.GenericInstantiation &&
        _typeDefinitions.ResolveTypeIdentity(type).IsEnum;

    private bool IsObjectEquals(CilInstruction call) =>
        _calledMethods.Resolve(call) is { Definition: { IsStatic: false, Name: "Equals" } definition, Signature.ParameterTypes.Length: 1 } &&
        _symbols.Format(definition.DeclaringType) is "System.Object" or "System.ValueType" or "System.Enum";

    // The box stores the argument in a new local, the prefix loads the
    // receiver's value, and the call compares it with the local. Every other
    // instruction stays as it is, with all it carries: a lowered runtime-async
    // method's suspension return stays one.
    private static CilMethodBody Splice(CilMethodBody body, List<(int Box, CliTypeIdentity Type)> sites)
    {
        var locals = body.Locals.ToBuilder();
        var localTypes = body.LocalSignatureTypes.ToBuilder();
        List<CilInstruction>[] replacements =
            [.. body.Instructions.Select(static instruction => new List<CilInstruction> { instruction })];
        foreach (var (box, type) in sites)
        {
            var argument = new CilOperand.Index(localTypes.Count);
            locals.Add(type.StackKind);
            localTypes.Add(type);
            replacements[box] = [new CilInstruction(0, 1, CilOperation.StoreLocal, argument)];
            replacements[box + 1] = [new CilInstruction(0, 1, CilOperation.LoadObject, new CilOperand.TypeIdentity(type))];
            replacements[box + 2] =
            [
                new CilInstruction(0, 1, CilOperation.LoadLocal, argument),
                new CilInstruction(0, 1, CilOperation.CompareEqual, new CilOperand.None()),
            ];
        }

        return RenumberedInstructions.Splice(body, replacements) with
        {
            LocalSignatureTypes = localTypes.ToImmutable(),
            Locals = locals.ToImmutable(),
        };
    }
}
