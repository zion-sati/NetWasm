// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis;

internal sealed class ConstrainedCallRewriter(
    ITypeFinder types,
    ITypeDefinitionResolver typeDefinitions,
    IMethodRepository methods,
    IMethodInstanceResolver methodInstances,
    ISymbolFormatter symbols,
    IConstrainedCallTargetResolver targets,
    IRuntimeIntrinsicRegistry intrinsics) : IMethodRewriteRule
{
    public CilMethodBody Rewrite(CilMethodBody body)
    {
        var instructions = body.Instructions.ToArray();
        var changed = false;
        var boxed = new List<(int Prefix, CliTypeIdentity Type, ImmutableArray<CliTypeIdentity> Arguments)>();
        for (var index = 1; index < instructions.Length; index++)
        {
            var call = instructions[index];
            if (call.Operation is not (CilOperation.Call or
                    CilOperation.CallVirtual or CilOperation.LoadFunction) ||
                instructions[index - 1].Operation != CilOperation.Constrained ||
                instructions[index - 1].Operand is not CilOperand.TypeIdentity constrained)
            {
                continue;
            }
            var enclosingTypeArguments = body.MethodInstance?.DeclaringType.Shape ==
                CliTypeShape.GenericInstantiation
                    ? body.MethodInstance.DeclaringType.TypeArguments
                    : ImmutableArray<CliTypeIdentity>.Empty;
            var enclosingMethodArguments = body.MethodInstance?.MethodArguments ??
                ImmutableArray<CliTypeIdentity>.Empty;
            var constrainedType = constrained.Value.Substitute(
                enclosingTypeArguments,
                enclosingMethodArguments);
            if (constrainedType.Shape is not (CliTypeShape.Primitive or
                    CliTypeShape.Named or CliTypeShape.GenericInstantiation))
            {
                continue;
            }
            var declaration = call.Operand switch
            {
                CilOperand.Entity entity => methods.GetMethod(entity.Key),
                CilOperand.MethodInstance instance => instance.Value.Definition,
                _ => throw new InvalidOperationException(
                    "constrained call has no method operand"),
            };
            // A static virtual resolves on the named type itself; an instance method on an
            // unsealed reference type still dispatches on the receiver's runtime type.
            var concreteType = typeDefinitions.ResolveTypeIdentity(constrainedType);
            if (!concreteType.IsValueType && !concreteType.IsSealed && !declaration.IsStatic)
            {
                continue;
            }
            var typeArguments = constrainedType.Shape ==
                CliTypeShape.GenericInstantiation
                    ? constrainedType.TypeArguments
                    : [];
            var methodArguments = call.Operand is CilOperand.MethodInstance methodCall
                ? methodCall.Value.MethodArguments
                : [];
            var callSignature = call.Operand is CilOperand.MethodInstance instanceCall
                ? instanceCall.Value.Signature
                : declaration.Signature;
            var implementation = targets.Resolve(new ConstrainedCallTargetRequest(
                constrainedType,
                concreteType,
                declaration,
                callSignature,
                typeArguments,
                methodArguments));
            if (call.Operation is CilOperation.Call or CilOperation.CallVirtual &&
                InheritedValueTypeToString(concreteType, implementation, constrainedType) is { } byReference)
            {
                instructions[index - 1] = instructions[index - 1] with
                {
                    Operation = CilOperation.Nop,
                    Operand = new CilOperand.None(),
                };
                instructions[index] = call with
                {
                    Operation = CilOperation.Call,
                    Operand = new CilOperand.MethodInstance(byReference),
                };
                changed = true;
                continue;
            }
            var directOperation = call.Operation switch
            {
                // Resolving a sealed reference target does not prove its receiver
                // non-null. Keep callvirt so emission checks the loaded reference,
                // even when the target body never dereferences this.
                CilOperation.CallVirtual when !concreteType.IsValueType => CilOperation.CallVirtual,
                CilOperation.Call or CilOperation.CallVirtual => CilOperation.Call,
                _ => CilOperation.LoadFunction,
            };
            // A value type's own instance method takes the managed pointer the
            // prefix receives, as a call through the address does, so only an
            // inherited or default implementation still needs the prefix. An
            // enum declares no methods, so its calls keep it.
            if (call.Operation is CilOperation.Call or CilOperation.LoadFunction ||
                directOperation == CilOperation.Call && concreteType.IsValueType &&
                !implementation.IsStatic && implementation.DeclaringType == concreteType.Key)
            {
                instructions[index - 1] = instructions[index - 1] with
                {
                    Operation = CilOperation.Nop,
                    Operand = new CilOperand.None(),
                };
            }
            var implementationTypeArguments = implementation.Key == declaration.Key &&
                call.Operand is CilOperand.MethodInstance declarationCall &&
                declarationCall.Value.DeclaringType.Shape == CliTypeShape.GenericInstantiation
                    ? declarationCall.Value.DeclaringType.TypeArguments
                    : typeArguments;
            var resolved = ConstructedInstance(
                implementation,
                implementationTypeArguments,
                methodArguments);
            // A value type that does not implement the method, so that a default
            // interface method runs, calls it virtually on a box of its value
            // (ECMA-335 III.2.1), which dispatch binds to the most specific
            // default; what the method does to the box leaves the caller's value
            // as it was.
            if (concreteType.IsValueType && !implementation.IsStatic && directOperation == CilOperation.Call &&
                typeDefinitions.ResolveTypeIdentity(resolved.DeclaringType).IsInterface)
            {
                boxed.Add((index - 1, constrainedType, resolved.Signature.ParameterSignatureTypes));
                instructions[index] = call with { Operation = CilOperation.CallVirtual };
                changed = true;
                continue;
            }
            // A value type whose method a reference type implements (System.Enum's methods for an enum, such as its
            // explicit ISpanFormattable.TryFormat and IConvertible members) takes the call on a box of its value, as
            // the prefix does (ECMA-335 III.2.1): that method's this is an object. The box's type is exact, so the
            // call is direct. Only the intrinsics whose emitters read the value at the prefix's managed pointer keep
            // the prefix.
            if (concreteType.IsValueType && !implementation.IsStatic && directOperation == CilOperation.Call &&
                implementation.DeclaringType != concreteType.Key &&
                !typeDefinitions.ResolveTypeIdentity(resolved.DeclaringType).IsValueType &&
                !TakesConstrainedReceiver(implementation))
            {
                boxed.Add((index - 1, constrainedType, resolved.Signature.ParameterSignatureTypes));
                instructions[index] = call with
                {
                    Operation = CilOperation.Call,
                    Operand = new CilOperand.MethodInstance(resolved),
                };
                changed = true;
                continue;
            }
            instructions[index] = call with
            {
                Operation = directOperation,
                Operand = new CilOperand.MethodInstance(resolved),
            };
            changed = true;
        }
        if (!changed)
        {
            return body;
        }
        var rewritten = body with { Instructions = [.. instructions] };
        return boxed.Count == 0 ? rewritten : Box(rewritten, boxed);
    }

    // Each boxed call's prefix becomes: the arguments into new locals, the value
    // at the receiver's address boxed, and the arguments back on the stack.
    private static CilMethodBody Box(
        CilMethodBody body,
        List<(int Prefix, CliTypeIdentity Type, ImmutableArray<CliTypeIdentity> Arguments)> sites)
    {
        var locals = body.Locals.ToBuilder();
        var signatureTypes = body.LocalSignatureTypes.ToBuilder();
        var replacements = body.Instructions.Select(static instruction => new List<CilInstruction> { instruction }).ToArray();
        foreach (var (prefix, type, arguments) in sites)
        {
            var first = locals.Count;
            foreach (var argument in arguments)
            {
                locals.Add(argument.StackKind);
                signatureTypes.Add(argument);
            }
            var sequence = new List<CilInstruction>();
            for (var argument = arguments.Length - 1; argument >= 0; argument--)
            {
                sequence.Add(Instruction(CilOperation.StoreLocal, new CilOperand.Index(first + argument)));
            }
            sequence.Add(Instruction(CilOperation.LoadObject, new CilOperand.TypeIdentity(type)));
            sequence.Add(Instruction(CilOperation.Box, new CilOperand.TypeIdentity(type)));
            for (var argument = 0; argument < arguments.Length; argument++)
            {
                sequence.Add(Instruction(CilOperation.LoadLocal, new CilOperand.Index(first + argument)));
            }
            replacements[prefix] = sequence;
        }
        return RenumberedInstructions.Splice(body, replacements) with
        {
            Locals = locals.ToImmutable(),
            LocalSignatureTypes = signatureTypes.ToImmutable(),
        };
    }

    private static CilInstruction Instruction(CilOperation operation, CilOperand operand) => new(0, 1, operation, operand);

    // A value type that inherits a parameterless ToString from Object or ValueType still has its
    // managed pointer on the stack, not a box, so a direct call would read the value as an object.
    // CoreLib's by-reference helper answers with the value type's name, as the boxed call does.
    // The intrinsics whose emitters take a constrained call's receiver as the managed pointer to the value
    // (EnumEqualsIntrinsicEmitter, EnumGetHashCodeIntrinsicEmitter, EnumCompareToIntrinsicEmitter,
    // EnumHasFlagIntrinsicEmitter, EnumTypeCodeIntrinsicEmitter, ValueTypeEqualsIntrinsicEmitter,
    // ValueTypeGetHashCodeIntrinsicEmitter); every other inherited method, intrinsic or not, takes the box.
    private bool TakesConstrainedReceiver(MethodDefinitionModel implementation) =>
        intrinsics.TryGetIntrinsic(implementation.Key, out var intrinsic) && intrinsic is
            RuntimeIntrinsic.EnumEquals or RuntimeIntrinsic.EnumGetHashCode or RuntimeIntrinsic.EnumCompareTo or
            RuntimeIntrinsic.EnumHasFlag or RuntimeIntrinsic.EnumGetTypeCode or
            RuntimeIntrinsic.ValueTypeEquals or RuntimeIntrinsic.ValueTypeGetHashCode;

    private MethodInstanceModel? InheritedValueTypeToString(
        TypeDefinitionModel concreteType,
        MethodDefinitionModel implementation,
        CliTypeIdentity constrainedType)
    {
        if (!concreteType.IsValueType || concreteType.IsEnum || implementation.IsStatic ||
            implementation.Name != "ToString" || !implementation.Signature.ParameterTypes.IsEmpty ||
            symbols.Format(implementation.DeclaringType) is not ("System.Object" or "System.ValueType"))
        {
            return null;
        }
        var helper = types.FindType("System.Runtime.CompilerServices.RuntimeHelpers").Methods
            .Select(methods.GetMethod)
            .ContractMember(method => method.Name == "ValueTypeToString" && method.GenericArity == 1,
                "System.Runtime.CompilerServices.RuntimeHelpers", "ValueTypeToString", "of 1 type parameter(s)");
        return ConstructedInstance(helper, [], [constrainedType]);
    }

    private MethodInstanceModel ConstructedInstance(
        MethodDefinitionModel method,
        ImmutableArray<CliTypeIdentity> typeArguments,
        ImmutableArray<CliTypeIdentity> methodArguments) =>
        methodInstances.ResolveMethodInstance(
            method.Key.Assembly,
            method.Key.MetadataToken,
            symbols.Format(method),
            0,
            new CliGenericContext(typeArguments, methodArguments));

}
