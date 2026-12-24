// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.InterfaceMembers;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.ConstrainedCalls;

internal sealed class ConstrainedCallSiteReader(
    ITypeDefinitionResolver typeDefinitions,
    IMethodRepository methods,
    IConstrainedCallTargetResolver targets,
    IStaticInterfaceMethodResolver staticInterfaceMethods,
    IDispatchTargetResolver dispatchTargets,
    IConstrainedInstanceBuilder instances) : IConstrainedCallSiteReader
{
    private readonly ITypeDefinitionResolver _typeDefinitions = typeDefinitions ?? throw new ArgumentNullException(nameof(typeDefinitions));
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly IConstrainedCallTargetResolver _targets = targets ?? throw new ArgumentNullException(nameof(targets));
    private readonly IStaticInterfaceMethodResolver _staticInterfaceMethods =
        staticInterfaceMethods ?? throw new ArgumentNullException(nameof(staticInterfaceMethods));
    private readonly IDispatchTargetResolver _dispatchTargets = dispatchTargets ?? throw new ArgumentNullException(nameof(dispatchTargets));
    private readonly IConstrainedInstanceBuilder _instances = instances ?? throw new ArgumentNullException(nameof(instances));

    public ConstrainedCallSite? Read(CilMethodBody body, int index)
    {
        var prefix = body.Instructions[index - 1];
        var call = body.Instructions[index];
        if (call.Operation is not (CilOperation.Call or
                CilOperation.CallVirtual or CilOperation.LoadFunction) ||
            prefix.Operation != CilOperation.Constrained ||
            prefix.Operand is not CilOperand.TypeIdentity constrained)
        {
            return null;
        }
        var enclosingTypeArguments = body.MethodInstance is { } enclosing ? TypeArguments(enclosing.DeclaringType) : [];
        var enclosingMethodArguments = body.MethodInstance?.MethodArguments ??
            ImmutableArray<CliTypeIdentity>.Empty;
        var constrainedType = constrained.Value.Substitute(
            enclosingTypeArguments,
            enclosingMethodArguments);
        if (constrainedType.Shape is not (CliTypeShape.Primitive or
                CliTypeShape.Named or CliTypeShape.GenericInstantiation))
        {
            return null;
        }
        var declaration = call.Operand switch
        {
            CilOperand.Entity entity => _methods.GetMethod(entity.Key),
            CilOperand.MethodInstance instance => instance.Value.Definition,
            _ => throw new InvalidOperationException(
                "constrained call has no method operand"),
        };
        // A static virtual resolves on the named type itself; an instance method on an
        // unsealed reference type still dispatches on the receiver's runtime type.
        var concreteType = _typeDefinitions.ResolveTypeIdentity(constrainedType);
        if (!concreteType.IsValueType && !concreteType.IsSealed && !declaration.IsStatic)
        {
            return null;
        }
        var typeArguments = TypeArguments(constrainedType);
        var methodArguments = call.Operand is CilOperand.MethodInstance methodCall
            ? methodCall.Value.MethodArguments
            : [];
        var callSignature = call.Operand is CilOperand.MethodInstance instanceCall
            ? instanceCall.Value.Signature
            : declaration.Signature;
        MethodDefinitionModel implementation;
        if (InterfaceImplementation(constrainedType, declaration, call.Operand) is { } target)
        {
            // An implementation from a base type or an interface has that type's own arguments.
            implementation = target.Definition;
            typeArguments = TypeArguments(target.DeclaringType);
        }
        else
        {
            implementation = _targets.Resolve(new ConstrainedCallTargetRequest(
                constrainedType,
                concreteType,
                declaration,
                callSignature,
                typeArguments,
                methodArguments));
            if (implementation.Key == declaration.Key && call.Operand is CilOperand.MethodInstance own)
            {
                typeArguments = TypeArguments(own.Value.DeclaringType);
            }
        }
        return new ConstrainedCallSite(
            index,
            prefix,
            call,
            constrainedType,
            concreteType,
            declaration,
            implementation,
            typeArguments,
            methodArguments);
    }

    // The method an interface's method runs on the type, or null where the type has none or the method is not an interface's.
    private MethodInstanceModel? InterfaceImplementation(CliTypeIdentity type, MethodDefinitionModel declaration, CilOperand operand)
    {
        if (!declaration.IsStatic && !declaration.IsVirtual)
        {
            return null;
        }
        var called = operand is CilOperand.MethodInstance instance ? instance.Value : _instances.Build(declaration, [], []);
        if (declaration.IsStatic)
        {
            return _staticInterfaceMethods.Resolve(type, called);
        }
        return _typeDefinitions.ResolveTypeIdentity(called.DeclaringType).IsInterface
            ? _dispatchTargets.Resolve(called, type)?.Method
            : null;
    }

    private static ImmutableArray<CliTypeIdentity> TypeArguments(CliTypeIdentity type) =>
        type.Shape == CliTypeShape.GenericInstantiation ? type.TypeArguments : [];
}
