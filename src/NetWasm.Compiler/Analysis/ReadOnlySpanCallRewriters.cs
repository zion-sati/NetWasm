// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis;

internal sealed class CreateSpanCallRewriter(
    ICalledMethodResolver calledMethods,
    IReadOnlySpanDataResolver spanData,
    INonFallthroughEntryFinder entries) : IMethodRewriteRule
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly IReadOnlySpanDataResolver _spanData = spanData ?? throw new ArgumentNullException(nameof(spanData));
    private readonly INonFallthroughEntryFinder _entries = entries ?? throw new ArgumentNullException(nameof(entries));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Instructions.ToArray();
        var entryOffsets = _entries.Find(body);
        var changed = false;

        for (var index = 1; index < instructions.Length; index++)
        {
            var call = instructions[index];
            var token = instructions[index - 1];
            if (call.Operation != CilOperation.Call ||
                token.Operation != CilOperation.LoadFieldToken ||
                token.NextOffset != call.Offset ||
                entryOffsets.Contains(call.Offset) ||
                token.Operand is not CilOperand.FieldInstance fieldOperand)
            {
                continue;
            }

            var target = _calledMethods.Resolve(call);
            var resolved = _spanData.Resolve(target, fieldOperand.Value);
            if (resolved is null)
            {
                continue;
            }

            instructions[index - 1] = token with
            {
                Operation = CilOperation.Nop,
                Operand = new CilOperand.None(),
            };
            instructions[index] = call with
            {
                Operation = CilOperation.CreateReadOnlySpanFromRva,
                Operand = resolved,
            };
            changed = true;
        }

        return changed ? body with { Instructions = [.. instructions] } : body;
    }
}

// Roslyn creates a ReadOnlySpan<byte> over constant data as
// new ReadOnlySpan<byte>(&<PrivateImplementationDetails>.field, length) rather
// than through RuntimeHelpers.CreateSpan. Over the whole field it is the same
// view, so later passes read its length and elements as constants. Taking the
// address of a static field runs its type's static constructor, so the field's
// type must have none.
internal sealed class RvaPointerSpanRewriter(
    ICalledMethodResolver calledMethods,
    IFieldRepository fields,
    ITypeIdentityResolver typeIdentities,
    ITypeDefinitionResolver typeDefinitions,
    IMethodRepository methods,
    INonFallthroughEntryFinder entries) : IMethodRewriteRule
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly IFieldRepository _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly ITypeIdentityResolver _typeIdentities = typeIdentities ?? throw new ArgumentNullException(nameof(typeIdentities));
    private readonly ITypeDefinitionResolver _typeDefinitions = typeDefinitions ?? throw new ArgumentNullException(nameof(typeDefinitions));
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly INonFallthroughEntryFinder _entries = entries ?? throw new ArgumentNullException(nameof(entries));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Instructions.ToArray();
        var entryOffsets = _entries.Find(body);
        var changed = false;

        for (var index = 2; index < instructions.Length; index++)
        {
            if (instructions[index - 2] is not { Operation: CilOperation.LoadStaticFieldAddress } address ||
                instructions[index - 1] is not
                {
                    Operation: CilOperation.LoadInt32,
                    Operand: CilOperand.ConstantI4 length,
                } count ||
                instructions[index] is not { Operation: CilOperation.NewObject } construction ||
                entryOffsets.Contains(count.Offset) ||
                entryOffsets.Contains(construction.Offset) ||
                Field(address.Operand) is not { } field ||
                HasStaticConstructor(field.DeclaringType) ||
                View(_calledMethods.Resolve(construction), field, length.Value, _typeDefinitions) is not { } view)
            {
                continue;
            }

            instructions[index - 2] = address with { Operation = CilOperation.Nop, Operand = new CilOperand.None() };
            instructions[index - 1] = count with { Operation = CilOperation.Nop, Operand = new CilOperand.None() };
            instructions[index] = construction with
            {
                Operation = CilOperation.CreateReadOnlySpanFromRva,
                Operand = view,
            };
            changed = true;
        }

        return changed ? body with { Instructions = [.. instructions] } : body;
    }

    // The pointer constructor over the whole of a read-only initialized field.
    private static CilOperand.ReadOnlySpanData? View(
        MethodInstanceModel? constructor, FieldInstanceModel field, int length, ITypeDefinitionResolver typeDefinitions)
    {
        if (constructor is not { Definition: { Name: ".ctor", IsStatic: false } } ||
            !ReadOnlySpanElements.TryGetReadOnlySpanElement(constructor.DeclaringType, out var elementType) ||
            elementType.ContainsGenericParameters ||
            constructor.Signature.ParameterSignatureTypes is not
                [{ Shape: CliTypeShape.UnmanagedPointer }, { StackKind: CliValueKind.I4 }] ||
            !ReadOnlySpanElements.TryGetElementSize(elementType, typeDefinitions, out var elementSize) ||
            !field.Definition.IsStatic ||
            !field.Definition.IsInitOnly ||
            field.Definition.InitialData.IsDefaultOrEmpty ||
            length <= 0 ||
            (long)length * elementSize != field.Definition.InitialData.Length)
        {
            return null;
        }

        return new(field, constructor.DeclaringType, elementType, length);
    }

    private FieldInstanceModel? Field(CilOperand operand) => operand switch
    {
        CilOperand.FieldInstance instance => instance.Value,
        CilOperand.Entity { Key: var key } when _fields.GetField(key) is var definition =>
            new(definition, _typeIdentities.GetTypeIdentity(definition.DeclaringType), definition.SignatureType),
        _ => null,
    };

    private bool HasStaticConstructor(CliTypeIdentity type) =>
        _typeDefinitions.ResolveTypeIdentity(type).FindStaticConstructor(_methods) is not null;
}
