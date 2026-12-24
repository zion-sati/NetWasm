// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.Constants;

// A static readonly field is a compile-time constant where its owner's static
// constructor stores a constant in it before running anything else and never
// stores it again: nothing may write it once the type is initialized, and no
// code can read it before that store. Its load becomes the constant, which
// later folding sees, as .NET's JIT reads such a field. A primitive or enum
// field reads the constant as its width stores it, a reference field left
// null reads null, and one given a string literal reads that literal, the same
// object its store stored.
// Where the constructor does nothing else, the owner's fields hold their
// constants, or zero, from the start and running it has no effect, so the load
// needs no initialization check, as BitConverter.IsLittleEndian in
// CharUnicodeInfo's table lookups. Where it does more, as a later initializer
// that calls a method, the load keeps the owner's initialization, the field's
// address dropped as BeforeFieldInitEntryInitializer writes one, so the
// constructor still runs, and fails, where .NET's would.
// A field every store of which stores zero (0, false, null), wherever in the
// constructor, holds zero wherever it is read, before its store as after it,
// so it is that constant however much runs before the store. A call that
// takes nothing and is false on NetWasm (NetWasmPlatformChecks) stores zero
// too: a library's `static readonly bool IsDynamicCodeSupported =
// RuntimeFeature.IsDynamicCodeSupported` after another initializer is false,
// as Native AOT's preinitialization folds it, so the code it guards is no part
// of the program.
internal sealed class ConstantStaticFieldRewriter(
    IFieldRepository fields,
    ITypeIdentityResolver typeIdentities,
    ITypeDefinitionResolver typeDefinitions,
    IStaticConstructorStoreReader stores,
    IConstantFieldStorageReader storages) : IMethodRewriteRule
{
    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        List<CilInstruction>[]? replacements = null;
        for (var index = 0; index < body.Instructions.Length; index++)
        {
            var instruction = body.Instructions[index];
            // A volatile load keeps its memory semantics.
            if (instruction.Operation != CilOperation.LoadStaticField ||
                index > 0 && body.Instructions[index - 1].Operation == CilOperation.Volatile ||
                Constant(fields.GetField(CilOperands.FieldKey(instruction.Operand)), out var initializes) is not { } constant)
            {
                continue;
            }
            replacements ??= [.. body.Instructions.Select(original => new List<CilInstruction> { original })];
            replacements[index] = initializes
                ? [instruction with { Operation = CilOperation.LoadStaticFieldAddress }, Load(CilOperation.Pop, new CilOperand.None()), constant]
                : [constant];
        }
        return replacements is null ? body : RenumberedInstructions.Splice(body, replacements);
    }

    // The load of the constant the field holds, as its type reads back what was
    // stored, and whether reading it must still initialize its owner, or null.
    private CilInstruction? Constant(FieldDefinitionModel field, out bool initializes)
    {
        initializes = false;
        if (!field.IsStatic || !field.IsInitOnly || field.IsLiteral || !field.InitialData.IsDefaultOrEmpty)
        {
            return null;
        }
        if (storages.Read(field.SignatureType) is not { } storage) return null;
        var (reference, type) = storage;
        var owner = typeDefinitions.ResolveTypeIdentity(typeIdentities.GetTypeIdentity(field.DeclaringType));
        var initialization = stores.Read(owner);
        // A field the constructor does not store first holds zero where it does nothing else, or where it only
        // ever stores zero in it.
        if (!initialization.Constants.TryGetValue(field.Key, out var value))
        {
            if (!initialization.Complete && !initialization.ZeroFields.Contains(field.Key)) return null;
            value = new(StaticFieldConstantLoads.StackKind(reference, type), 0, 0);
        }
        initializes = !initialization.Complete;
        return value.Literal is { } literal
            ? reference ? Load(CilOperation.LoadString, new CilOperand.UserString(literal)) : null
            : StaticFieldConstantLoads.Load(reference, type, value.Kind, value.Integer, value.Real);
    }

    private static CilInstruction Load(CilOperation operation, CilOperand operand) =>
        StaticFieldConstantLoads.Instruction(operation, operand);
}
