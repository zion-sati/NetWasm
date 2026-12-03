// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// typeof(T).IsValueType, IsEnum, IsPrimitive, IsGenericType and IsByRefLike, for a T with no generic parameters in its
// identity, fold to what .NET reports, as the JIT folds these intrinsics: a method closed over T keeps only the branch
// its T takes (upstream's "if (typeof(T).IsEnum)" in a generic formatter, for example, reaches nothing of enums for
// T = object). A generic type's definition named by its token (typeof(Box<>)) has no parameters in its identity, and
// is answered as .NET answers for it.
internal sealed class ClosedTypePropertyCallRewriter(
    ICalledMethodResolver calledMethods,
    ISymbolFormatter symbols,
    ITypeDefinitionResolver types) : IMethodRewriteRule
{
    // The types Type.IsPrimitive reports, as signature primitives and by their full names.
    private static readonly FrozenSet<string> PrimitiveNames = FrozenSet.Create(StringComparer.Ordinal,
        "primitive:bool", "primitive:char", "primitive:i1", "primitive:u1", "primitive:i2", "primitive:u2",
        "primitive:i4", "primitive:u4", "primitive:i8", "primitive:u8", "primitive:f4", "primitive:f8",
        "primitive:nativeint", "primitive:nativeuint", "System.Boolean", "System.Char", "System.SByte", "System.Byte",
        "System.Int16", "System.UInt16", "System.Int32", "System.UInt32", "System.Int64", "System.UInt64",
        "System.IntPtr", "System.UIntPtr", "System.Single", "System.Double");

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);

        var instructions = body.Instructions.ToArray();
        var entryOffsets = GetNonFallthroughEntries(body);
        var changed = false;
        for (var index = 2; index < instructions.Length; index++)
        {
            var token = instructions[index - 2];
            var materialization = instructions[index - 1];
            var call = instructions[index];
            if (token.Operation != CilOperation.LoadTypeToken ||
                token.Operand is not CilOperand.TypeIdentity { Value: var type } ||
                type.ContainsGenericParameters ||
                materialization.Operation != CilOperation.MaterializeType ||
                call.Operation is not (CilOperation.Call or CilOperation.CallVirtual) ||
                token.NextOffset != materialization.Offset ||
                materialization.NextOffset != call.Offset ||
                entryOffsets.Contains(materialization.Offset) ||
                entryOffsets.Contains(call.Offset) ||
                Property(call) is not { } property)
            {
                continue;
            }

            instructions[index - 2] = token with
            {
                Operation = CilOperation.Nop,
                Operand = new CilOperand.None(),
            };
            instructions[index - 1] = materialization with
            {
                Operation = CilOperation.Nop,
                Operand = new CilOperand.None(),
            };
            instructions[index] = call with
            {
                Operation = CilOperation.LoadInt32,
                Operand = new CilOperand.ConstantI4(Answer(property, type) ? 1 : 0),
            };
            changed = true;
        }

        return changed ? body with { Instructions = [.. instructions] } : body;
    }

    private bool Answer(string property, CliTypeIdentity type)
    {
        while (type.Shape == CliTypeShape.Modified) type = type.ElementType!;
        return property switch
        {
            // A pointer, function pointer or by-reference type holds a value but is no value type, as .NET reports it.
            "get_IsValueType" => type.IsValueType && type.Shape is not
                (CliTypeShape.UnmanagedPointer or CliTypeShape.FunctionPointer or CliTypeShape.ManagedByReference),
            "get_IsEnum" => HasDefinition(type) && types.ResolveTypeIdentity(type).IsEnum,
            // A generic definition is a generic type as much as its instantiations are.
            "get_IsGenericType" => type.Shape == CliTypeShape.GenericInstantiation ||
                type.Shape == CliTypeShape.Named && types.ResolveTypeIdentity(type).GenericArity != 0,
            "get_IsPrimitive" => type.Shape switch
            {
                CliTypeShape.Primitive => PrimitiveNames.Contains(type.CanonicalName),
                // A named type always has its full name.
                CliTypeShape.Named => PrimitiveNames.Contains(type.FullName!),
                _ => false,
            },
            // TypedReference is byref-like, as .NET reports it.
            _ => type.Shape == CliTypeShape.Primitive
                ? type.CanonicalName == "primitive:typedref"
                : HasDefinition(type) && types.ResolveTypeIdentity(type).IsByRefLike,
        };
    }

    private static bool HasDefinition(CliTypeIdentity type) =>
        type.Shape is CliTypeShape.Named or CliTypeShape.GenericInstantiation;

    // The Type property the call reads, when it is one this rule answers.
    private string? Property(CilInstruction call)
    {
        var target = calledMethods.Resolve(call);
        return target is not null &&
            !target.Definition.IsStatic &&
            target.Definition.Name is "get_IsValueType" or "get_IsEnum" or "get_IsGenericType" or "get_IsPrimitive" or
                "get_IsByRefLike" &&
            symbols.Format(target.Definition.DeclaringType) == "System.Type" &&
            target.Signature.ReturnSignatureType.StackKind == CliValueKind.I4 &&
            target.Signature.ParameterSignatureTypes.IsEmpty
            ? target.Definition.Name
            : null;
    }

    private static HashSet<int> GetNonFallthroughEntries(CilMethodBody body)
    {
        var result = new HashSet<int>();
        foreach (var instruction in body.Instructions)
        {
            if (instruction.Operand is CilOperand.BranchTarget target)
            {
                result.Add(target.Offset);
            }
        }

        foreach (var region in body.ExceptionRegions)
        {
            result.Add(region.TryOffset);
            result.Add(checked(region.TryOffset + region.TryLength));
            result.Add(region.HandlerOffset);
            result.Add(checked(region.HandlerOffset + region.HandlerLength));
            if (region.FilterOffset is { } filterOffset)
            {
                result.Add(filterOffset);
            }
        }

        return result;
    }
}
