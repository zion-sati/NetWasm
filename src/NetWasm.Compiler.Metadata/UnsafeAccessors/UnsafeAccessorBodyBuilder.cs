// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.UnsafeAccessors;

/// <summary>Builds ordinary CIL so accessors use existing dispatch, initialization and GC analysis.</summary>
internal sealed class UnsafeAccessorBodyBuilder : IUnsafeAccessorBodyBuilder
{
    private static readonly CliTypeIdentity ObjectReference = CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference);
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.FromStackKind(CliValueKind.I4);

    public CilMethodBody Build(MethodInstanceModel accessor, UnsafeAccessorBinding binding)
    {
        ArgumentNullException.ThrowIfNull(accessor);
        ArgumentNullException.ThrowIfNull(binding);
        var instructions = ImmutableArray.CreateBuilder<CilInstruction>();
        var locals = ImmutableArray.CreateBuilder<CliTypeIdentity>();
        var writeBacks = new List<(int Argument, int Local)>();
        var maxStack = 1;
        // An UnsafeAccessorTypeAttribute position is declared object; the target takes the named type.
        var translations = accessor.Definition.UnsafeAccessor?.TypeTranslations;
        switch (binding)
        {
            case UnsafeAccessorBinding.Constructor constructor:
                LoadArguments(0, accessor.Signature.ParameterTypes.Length,
                    index => constructor.Target.Signature.ParameterSignatureTypes[index]);
                Emit(CilOperation.NewObject, new CilOperand.MethodInstance(constructor.Target));
                break;
            case UnsafeAccessorBinding.Method method:
                // Static accessors carry an owner parameter for binding only. Instance
                // accessors use callvirt even for nonvirtual targets, preserving null checks.
                LoadArguments(method.Target.Definition.IsStatic ? 1 : 0,
                    accessor.Signature.ParameterTypes.Length,
                    index => index == 0 ? method.Target.DeclaringType : method.Target.Signature.ParameterSignatureTypes[index - 1]);
                Emit(method.Target.Definition.IsStatic ? CilOperation.Call : CilOperation.CallVirtual,
                    new CilOperand.MethodInstance(method.Target));
                break;
            case UnsafeAccessorBinding.Field field:
                if (!field.Target.Definition.IsStatic)
                {
                    LoadArguments(0, 1, _ => field.Target.DeclaringType);
                }

                Emit(field.Target.Definition.IsStatic
                        ? CilOperation.LoadStaticFieldAddress
                        : CilOperation.LoadFieldAddress,
                    new CilOperand.FieldInstance(field.Target));
                break;
            case UnsafeAccessorBinding.ArrayConstructor array:
                Allocate(array.ArrayType, 0, array.ArgumentCount, 0);
                break;
            case UnsafeAccessorBinding.Failure failure:
                foreach (var argument in failure.Arguments)
                {
                    Emit(argument switch
                    {
                        CilOperand.UserString => CilOperation.LoadString,
                        CilOperand.ConstantI4 => CilOperation.LoadInt32,
                        _ => throw new ArgumentException("An exception constructor argument is a string or an int32.",
                            nameof(binding)),
                    }, argument);
                }
                maxStack = Math.Max(maxStack, failure.Arguments.Length);
                Emit(CilOperation.NewObject, new CilOperand.MethodInstance(failure.ExceptionConstructor));
                Emit(CilOperation.Throw, new CilOperand.None());
                return Body();
        }

        // A translated byref reaches the caller's location only when the target returns, as desktop's accessor
        // stores its local back after the call.
        foreach (var (argument, local) in writeBacks)
        {
            Emit(CilOperation.LoadArgument, new CilOperand.Index(argument));
            Emit(CilOperation.LoadLocal, new CilOperand.Index(local));
            Emit(CilOperation.StoreObject, new CilOperand.TypeIdentity(ObjectReference));
        }
        if (writeBacks.Count != 0) maxStack = Math.Max(maxStack, 3);
        Emit(CilOperation.Return, new CilOperand.None());
        return Body();

        // Desktop's accessor checks each translated argument (unsafeaccessors.cpp, EmitTypeCheck): an object it casts
        // to the named type; a byref's object it casts or unboxes into a local of the named type, passing the local's
        // address; a pointer it passes unchecked.
        void LoadArguments(int first, int end, Func<int, CliTypeIdentity> targetType)
        {
            maxStack = Math.Max(maxStack, end - first);
            for (var index = first; index < end; index++)
            {
                Emit(CilOperation.LoadArgument, new CilOperand.Index(index));
                if (translations?.Parameter(index) is null) continue;
                switch (accessor.Signature.ParameterTypes[index])
                {
                    case CliValueKind.NativeInt:
                        break;
                    case CliValueKind.ManagedAddress:
                        var target = targetType(index);
                        var element = target.Shape == CliTypeShape.ManagedByReference ? target.ElementType! : target;
                        var local = locals.Count;
                        locals.Add(element);
                        Emit(CilOperation.LoadObject, new CilOperand.TypeIdentity(ObjectReference));
                        Emit(element.IsValueType ? CilOperation.UnboxAny : CilOperation.CastClass,
                            new CilOperand.TypeIdentity(element));
                        Emit(CilOperation.StoreLocal, new CilOperand.Index(local));
                        Emit(CilOperation.LoadLocalAddress, new CilOperand.Index(local));
                        if (!translations.IsIn(index)) writeBacks.Add((index, local));
                        break;
                    default:
                        Emit(CilOperation.CastClass, new CilOperand.TypeIdentity(targetType(index)));
                        break;
                }
            }
        }

        // A multidimensional array takes its lengths, or its lower bounds and lengths, at once. A single-dimensional
        // array takes its length, and each further length allocates every element of the level above, as the
        // runtime's jagged array constructor does: a level whose length is zero reads none of the lengths below it.
        void Allocate(CliTypeIdentity type, int first, int count, int depth)
        {
            if (type.Shape == CliTypeShape.Array)
            {
                for (var index = first; index < first + count; index++)
                    Emit(CilOperation.LoadArgument, new CilOperand.Index(index));
                maxStack = Math.Max(maxStack, depth + count);
                Emit(count == type.ArrayRank ? CilOperation.NewRectangularArray : CilOperation.NewBoundedRectangularArray,
                    new CilOperand.TypeIdentity(type));
                return;
            }

            Emit(CilOperation.LoadArgument, new CilOperand.Index(first));
            Emit(CilOperation.NewArray, new CilOperand.TypeIdentity(type.ElementType!));
            maxStack = Math.Max(maxStack, depth + 1);
            if (count == 1) return;

            var array = locals.Count;
            locals.Add(type);
            var element = locals.Count;
            locals.Add(Int32);
            Emit(CilOperation.StoreLocal, new CilOperand.Index(array));
            Emit(CilOperation.LoadInt32, new CilOperand.ConstantI4(0));
            Emit(CilOperation.StoreLocal, new CilOperand.Index(element));
            var toCondition = instructions.Count;
            Emit(CilOperation.Branch, new CilOperand.BranchTarget(0));
            var loop = instructions.Count;
            Emit(CilOperation.LoadLocal, new CilOperand.Index(array));
            Emit(CilOperation.LoadLocal, new CilOperand.Index(element));
            Allocate(type.ElementType!, first + 1, count - 1, depth + 2);
            Emit(CilOperation.StoreArrayElementReference, new CilOperand.None());
            Emit(CilOperation.LoadLocal, new CilOperand.Index(element));
            Emit(CilOperation.LoadInt32, new CilOperand.ConstantI4(1));
            Emit(CilOperation.Add, new CilOperand.None());
            Emit(CilOperation.StoreLocal, new CilOperand.Index(element));
            instructions[toCondition] = instructions[toCondition] with
            {
                Operand = new CilOperand.BranchTarget(instructions.Count),
            };
            Emit(CilOperation.LoadLocal, new CilOperand.Index(element));
            Emit(CilOperation.LoadArgument, new CilOperand.Index(first));
            Emit(CilOperation.BranchIfLessThanSigned, new CilOperand.BranchTarget(loop));
            Emit(CilOperation.LoadLocal, new CilOperand.Index(array));
            maxStack = Math.Max(maxStack, depth + 3);
        }

        void Emit(CilOperation operation, CilOperand operand) =>
            instructions.Add(new CilInstruction(instructions.Count, instructions.Count + 1, operation, operand));

        CilMethodBody Body() => new(accessor.Definition, maxStack, [.. locals.Select(local => local.StackKind)],
            instructions.ToImmutable())
        {
            MethodInstance = accessor,
            LocalSignatureTypes = locals.ToImmutable(),
        };
    }
}
