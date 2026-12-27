// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Delegates;
using NetWasm.Compiler.Core.IntermediateRepresentation.Members;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

/// <summary>Reads the members and type facts reflection finds in the running program, and the methods it calls by name.</summary>
internal sealed class KeptReflectionReader : IKeptProgramPartReader
{
    public ReachableProgram Read(ReachableProgram program, KeptProgramReader reader)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(reader);
        return program with
        {
            RequiresTypeFacts = reader.Bool(),
            RequiresGenericArguments = reader.Bool(),
            RequiresDeclaringTypes = reader.Bool(),
            RequiresGenericDefinitions = reader.Bool(),
            RequiresAssemblies = reader.Bool(),
            RequiresElementTypes = reader.Bool(),
            RequiresNullableUnderlyingTypes = reader.Bool(),
            RequiresTypeAttributes = reader.Bool(),
            RequiresInterfaces = reader.Bool(),
            RequiresManifestResources = reader.Bool(),
            RequiresAssemblyNames = reader.Bool(),
            RequiresAssemblyEnumeration = reader.Bool(),
            NamedMemberDescriptors = [.. reader.Many(reader.String)],
            MethodDescriptors = reader.Values(reader.Method, static method => method.CanonicalName),
            FieldDescriptors = reader.Values(reader.Field, static field => field.CanonicalName),
            PropertyDescriptors = reader.Values(() => ReadProperty(reader), static property => property.CanonicalName),
            ObjectArrayDelegateAdapters = reader.Pairs(reader.String, () => ReadAdapter(reader)),
            MemberExecution = ReadExecution(reader),
        };
    }

    private static PropertyInstanceModel ReadProperty(KeptProgramReader reader) => new(
        new(reader.Entity(), reader.Entity(), reader.String(), reader.Type(), reader.Many(reader.Type), reader.OptionalEntity(), reader.OptionalEntity()),
        reader.Type(), reader.Type(), reader.Many(reader.Type), reader.Optional(reader.Method), reader.Optional(reader.Method));

    private static ObjectArrayDelegateAdapterPlan ReadAdapter(KeptProgramReader reader) =>
        new(reader.Method(), reader.Type(), reader.Optional(reader.Method), reader.Method(), reader.Bool());

    private static MemberExecutionPlan ReadExecution(KeptProgramReader reader) => new(
        reader.Pairs(reader.String, () => new MemberMethodExecutionPlan(reader.Method(), reader.Method(), reader.Bool(), reader.Targets())),
        reader.Values(reader.Field, static field => field.CanonicalName),
        reader.Optional(reader.Method))
    {
        MethodInvokers = [.. reader.Many(reader.Entity)],
        DelegateInvocation = reader.Optional(() => new DelegateDynamicInvokePlan(
            reader.Values(reader.Method, static method => method.CanonicalName), [.. reader.Many(reader.Entity)],
            reader.Method(), reader.Method(), reader.Method(), reader.Method())),
    };
}
