// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.MethodLookups;

internal sealed class ConstantLookupReader(
    ICalledMethodResolver calls,
    IFieldRepository fields,
    ISymbolFormatter symbols,
    AssemblyIdentity coreLibrary) : IConstantLookupReader
{
    private readonly ICalledMethodResolver _calls = calls ??
        throw new ArgumentNullException(nameof(calls));
    private readonly IFieldRepository _fields = fields ??
        throw new ArgumentNullException(nameof(fields));
    private readonly ISymbolFormatter _symbols = symbols ??
        throw new ArgumentNullException(nameof(symbols));

    // The call's constant arguments, as C# compiles them: ldstr name; ldc.i4 flags; ldnull for a binder; a return type
    // (ldnull, or typeof(T)); the Type[] built in place (ldc.i4 n; newarr Type; then for each element dup; ldc.i4 i;
    // typeof(T) [.MakeByRefType()]; stelem.ref), or Type.EmptyTypes or Array.Empty<Type>(); ldnull for modifiers. They
    // must follow one another, with nothing branching into them, from the name to the call.
    public ConstantLookup? Read(
        StackSlotProducers producers, int call, int slot, MemberLookupKind kind, ImmutableArray<LookupArgument> arguments)
    {
        ArgumentNullException.ThrowIfNull(producers);
        var instructions = producers.Body.Instructions;
        // The name is the sequence's entry, which the producers found; the other arguments may not be entered.
        if (producers.Find(call, slot) is not { } first ||
            instructions[first] is not { Operation: CilOperation.LoadString, Operand: CilOperand.UserString { Value: var name } })
        {
            return null;
        }
        var position = first + 1;
        var flags = LookupFlags.Default;
        CliTypeIdentity? returnType = null;
        var parameters = ImmutableArray<CliTypeIdentity>.Empty;
        foreach (var argument in arguments.Skip(1))
        {
            var next = Next();
            switch (argument)
            {
                case LookupArgument.Flags when next is { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 value } &&
                    (value.Value & ~LookupFlags.Supported) == 0:
                    flags = value.Value;
                    break;
                case LookupArgument.Null when next is { Operation: CilOperation.LoadNull }:
                    break;
                case LookupArgument.ReturnType when next is { Operation: CilOperation.LoadNull }:
                    break;
                // typeof(T): its type token, then the materialization that follows it.
                case LookupArgument.ReturnType when next is { Operation: CilOperation.LoadTypeToken, Operand: CilOperand.TypeIdentity token }:
                    position++;
                    returnType = token.Value;
                    break;
                case LookupArgument.Types:
                    if (ReadTypes(next) is not { } types)
                    {
                        return null;
                    }
                    parameters = types;
                    break;
                default:
                    return null;
            }
        }
        return position == call ? new(new(kind, name, flags, parameters, returnType), first) : null;

        // Nothing branches into the arguments: the producers found the name across them.
        CilInstruction? Peek() => position < call ? instructions[position] : null;

        CilInstruction? Next() => Peek() is { } instruction ? instructions[position++] : null;

        // The array, whose first instruction is read: its element types, or none for Type.EmptyTypes or Array.Empty<Type>(),
        // as a call or inlined to its EmptyArray<T>.Value, of the core library that declares Type (whose only Empty<T>
        // is Array's). A program must answer the same at every optimization level, and only some inline that call.
        ImmutableArray<CliTypeIdentity>? ReadTypes(CilInstruction? start)
        {
            if (start is { Operation: CilOperation.Call })
            {
                return _calls.Resolve(start) is { Definition.Name: "Empty", MethodArguments.Length: 1 } empty &&
                    empty.Definition.Key.Assembly == coreLibrary
                    ? ImmutableArray<CliTypeIdentity>.Empty
                    : null;
            }
            if (start is { Operation: CilOperation.LoadStaticField, Operand: var operand })
            {
                var field = operand is CilOperand.FieldInstance instance
                    ? instance.Value.Definition
                    : _fields.GetField(((CilOperand.Entity)operand).Key);
                return field.Key.Assembly == coreLibrary &&
                    (field.Name == "EmptyTypes" ||
                        field.Name == "Value" && _symbols.Format(field.DeclaringType).EndsWith("EmptyArray`1", StringComparison.Ordinal))
                    ? ImmutableArray<CliTypeIdentity>.Empty
                    : null;
            }
            if (start is not { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 count } || count.Value < 0 ||
                Next() is not { Operation: CilOperation.NewArray })
            {
                return null;
            }
            var elements = ImmutableArray.CreateBuilder<CliTypeIdentity>(count.Value);
            for (var element = 0; element < count.Value; element++)
            {
                if (Next() is not { Operation: CilOperation.Duplicate } ||
                    Next() is not { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 at } || at.Value != element ||
                    Next() is not { Operation: CilOperation.LoadTypeToken, Operand: CilOperand.TypeIdentity token } ||
                    Next() is not { Operation: CilOperation.MaterializeType })
                {
                    return null;
                }
                var type = token.Value;
                if (Peek() is { Operation: CilOperation.CallVirtual or CilOperation.Call } byRef &&
                    _calls.Resolve(byRef) is { Definition.Name: "MakeByRefType" } made &&
                    _symbols.Format(made.Definition.DeclaringType) == "System.Type")
                {
                    position++;
                    type = CliTypeIdentity.ManagedByReference(type);
                }
                if (Next() is not { Operation: CilOperation.StoreArrayElementReference })
                {
                    return null;
                }
                elements.Add(type);
            }
            return elements.MoveToImmutable();
        }
    }
}
