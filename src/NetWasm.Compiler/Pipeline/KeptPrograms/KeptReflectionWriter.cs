// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Delegates;
using NetWasm.Compiler.Core.IntermediateRepresentation.Members;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

/// <summary>Writes the members and type facts reflection finds in the running program, and the methods it calls by name.</summary>
internal sealed class KeptReflectionWriter : IKeptProgramPartWriter
{
    public void Write(ReachableProgram program, KeptProgramWriter writer)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(writer);
        writer.Bool(program.RequiresTypeFacts);
        writer.Bool(program.RequiresGenericArguments);
        writer.Bool(program.RequiresDeclaringTypes);
        writer.Bool(program.RequiresGenericDefinitions);
        writer.Bool(program.RequiresAssemblies);
        writer.Bool(program.RequiresElementTypes);
        writer.Bool(program.RequiresNullableUnderlyingTypes);
        writer.Bool(program.RequiresTypeAttributes);
        writer.Bool(program.RequiresInterfaces);
        writer.Bool(program.RequiresManifestResources);
        writer.Bool(program.RequiresAssemblyNames);
        writer.Bool(program.RequiresAssemblyEnumeration);
        writer.Many(program.NamedMemberDescriptors, writer.String);
        writer.Values(program.MethodDescriptors, writer.Method);
        writer.Values(program.FieldDescriptors, writer.Field);
        writer.Values(program.PropertyDescriptors, property => Write(property, writer));
        writer.Pairs(program.ObjectArrayDelegateAdapters, writer.String, adapter => Write(adapter, writer));
        Write(program.MemberExecution, writer);
    }

    private static void Write(PropertyInstanceModel property, KeptProgramWriter writer)
    {
        var definition = property.Definition;
        writer.Entity(definition.Key);
        writer.Entity(definition.DeclaringType);
        writer.String(definition.Name);
        writer.Type(definition.PropertyType);
        writer.Many(definition.IndexParameterTypes, writer.Type);
        writer.OptionalEntity(definition.Getter);
        writer.OptionalEntity(definition.Setter);
        writer.Type(property.DeclaringType);
        writer.Type(property.PropertyType);
        writer.Many(property.IndexParameterTypes, writer.Type);
        writer.Optional(property.Getter, writer.Method);
        writer.Optional(property.Setter, writer.Method);
    }

    private static void Write(ObjectArrayDelegateAdapterPlan adapter, KeptProgramWriter writer)
    {
        writer.Method(adapter.Factory);
        writer.Type(adapter.DelegateType);
        writer.Optional(adapter.Invoke, writer.Method);
        writer.Method(adapter.Target);
        writer.Bool(adapter.IsSupported);
    }

    private static void Write(MemberExecutionPlan plan, KeptProgramWriter writer)
    {
        writer.Pairs(plan.Methods, writer.String, method =>
        {
            writer.Method(method.Descriptor);
            writer.Method(method.Callee);
            writer.Bool(method.RequiresDispatch);
            writer.Targets(method.Targets);
        });
        writer.Values(plan.Fields, writer.Field);
        writer.Optional(plan.UnsupportedTarget, writer.Method);
        writer.Many(plan.MethodInvokers, writer.Entity);
        writer.Optional(plan.DelegateInvocation, invocation =>
        {
            writer.Values(invocation.Methods, writer.Method);
            writer.Many(invocation.Invokers, writer.Entity);
            writer.Method(invocation.UnsupportedTarget);
            writer.Method(invocation.ArgumentTarget);
            writer.Method(invocation.ParameterCountTarget);
            writer.Method(invocation.InvocationTarget);
        });
    }
}
