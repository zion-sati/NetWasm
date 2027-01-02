// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Analysis.AddressTakenValues;

internal interface INullableUnboxExpander
{
    // The body with each unbox.any Nullable<T> that can be built field by field, of those at the instructions expands
    // accepts, so built, and each one built: its instruction in the body it was in, the local that holds its value, and
    // for a struct T the local that holds the T read out of the box, which must split too.
    CilMethodBody Rewrite(
        CilMethodBody body,
        Func<int, bool> expands,
        out ImmutableArray<(int Unbox, int Local, int? Payload)> expanded);
}

// unbox.any Nullable<T> builds its value whole, so the local it is stored to stays one block of memory. It becomes the
// value built field by field in a local of its own, which the struct replacer splits:
//
//   ldloca t; initobj Nullable<T>; dup; brfalse none
//   castclass T; unbox.any T; stloc v
//   ldloca t; ldloc v; stfld value; ldloca t; ldc.i4.1; stfld hasValue; br done
//   none: pop
//   done: ldloc t
//
// A null object gives the default. Any other object must be a boxed T exactly, as desktop's Unbox_Nullable requires.
// unbox.any T takes an enum for its underlying primitive and the primitive for the enum, so for those castclass T
// throws the InvalidCastException unbox.any Nullable<T> throws first; a struct's or a vector's unbox.any T takes only a
// boxed T and needs none. Only a Nullable<T> whose locals split is expanded; any other keeps its unbox, which builds
// it with fewer copies. NullableUnboxSplitter keeps an expansion only where the struct replacer then splits its local,
// and for a struct T the local of the T, which the replacer reads field by field out of the box.
internal sealed class NullableUnboxExpander(INullableTypeResolver nullableTypes, IStructSplitShapes shapes)
    : INullableUnboxExpander
{
    private readonly INullableTypeResolver _nullableTypes = nullableTypes ??
        throw new ArgumentNullException(nameof(nullableTypes));
    private readonly IStructSplitShapes _shapes = shapes ?? throw new ArgumentNullException(nameof(shapes));

    public CilMethodBody Rewrite(
        CilMethodBody body,
        Func<int, bool> expands,
        out ImmutableArray<(int Unbox, int Local, int? Payload)> expanded)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(expands);
        var built = ImmutableArray.CreateBuilder<(int Unbox, int Local, int? Payload)>();
        List<CilInstruction>[]? replacements = null;
        ImmutableArray<CliValueKind>.Builder? locals = null;
        ImmutableArray<CliTypeIdentity>.Builder? localTypes = null;
        for (var index = 0; index < body.Instructions.Length; index++)
        {
            var unbox = body.Instructions[index];
            if (unbox is not { Operation: CilOperation.UnboxAny, Operand: CilOperand.TypeIdentity { Value: var nullable } } ||
                _nullableTypes.Resolve(nullable) is null ||
                _shapes.Shape(nullable) is not { DeclaredSize: false, Fields: var fields } || !expands(index))
            {
                continue;
            }
            // The field has an enum's underlying type whichever name of the enum the nullable has.
            var underlying = Field(fields, "value").FieldType;
            replacements ??= [.. body.Instructions.Select(static original => new List<CilInstruction> { original })];
            locals ??= body.Locals.ToBuilder();
            localTypes ??= body.LocalSignatureTypes.ToBuilder();
            var value = locals.Count;
            locals.Add(nullable.StackKind);
            localTypes.Add(nullable);
            var payload = locals.Count;
            locals.Add(underlying.StackKind);
            localTypes.Add(underlying);
            replacements[index] = Expansion(unbox, nullable, underlying, fields, value, payload);
            built.Add((index, value, underlying.StackKind == CliValueKind.ValueType ? payload : null));
        }
        expanded = built.ToImmutable();
        if (replacements is null) return body;
        var spliced = RenumberedInstructions.Splice(
            body with { Locals = locals!.ToImmutable(), LocalSignatureTypes = localTypes!.ToImmutable() }, replacements);
        // Each expansion holds one value more than the unbox it replaces: the local's address above the object.
        return spliced with { MaxStack = checked(body.MaxStack + 1) };
    }

    private static List<CilInstruction> Expansion(CilInstruction unbox, CliTypeIdentity nullable, CliTypeIdentity underlying,
        ImmutableArray<StructField> fields, int value, int payload)
    {
        CilInstruction Make(CilOperation operation, CilOperand operand) => unbox with { Operation = operation, Operand = operand };
        var none = new CilOperand.None();
        // A primitive's or an enum's unbox.any also takes the other of the two.
        var lenient = underlying.StackKind is not (CliValueKind.ValueType or CliValueKind.V128);
        var cast = lenient ? 1 : 0;
        return
        [
            Make(CilOperation.LoadLocalAddress, new CilOperand.Index(value)),
            Make(CilOperation.InitializeObject, new CilOperand.TypeIdentity(nullable)),
            Make(CilOperation.Duplicate, none),
            Make(CilOperation.BranchIfFalse, RenumberedInstructions.Local(13 + cast)),
            .. lenient ? [Make(CilOperation.CastClass, new CilOperand.TypeIdentity(underlying))] : Array.Empty<CilInstruction>(),
            Make(CilOperation.UnboxAny, new CilOperand.TypeIdentity(underlying)),
            Make(CilOperation.StoreLocal, new CilOperand.Index(payload)),
            Make(CilOperation.LoadLocalAddress, new CilOperand.Index(value)),
            Make(CilOperation.LoadLocal, new CilOperand.Index(payload)),
            Make(CilOperation.StoreField, new CilOperand.FieldInstance(Field(fields, "value"))),
            Make(CilOperation.LoadLocalAddress, new CilOperand.Index(value)),
            Make(CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            Make(CilOperation.StoreField, new CilOperand.FieldInstance(Field(fields, "hasValue"))),
            Make(CilOperation.Branch, RenumberedInstructions.Local(14 + cast)),
            Make(CilOperation.Pop, none),
            Make(CilOperation.LoadLocal, new CilOperand.Index(value)),
        ];
    }

    private static FieldInstanceModel Field(ImmutableArray<StructField> fields, string name) =>
        fields.Single(field => field.Instance.Definition.Name == name).Instance;
}
