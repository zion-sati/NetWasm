// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Members;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Analysis.MemberExecution;

// A struct's own method or field, or one of Object's or an interface's methods that a struct in the program implements.
// A constructor runs on a new struct, and a nullable's methods change nothing.
internal sealed class StructChangeClassifier(INullableTypeResolver nullableTypes) : IStructChangeClassifier
{
    private readonly INullableTypeResolver _nullableTypes = nullableTypes ??
        throw new ArgumentNullException(nameof(nullableTypes));

    public bool MayChange(MemberExecutionPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        return plan.Methods.Values.Any(method =>
                method.Descriptor.Definition is { IsStatic: false, Name: not ".ctor" } &&
                (IsStruct(method.Descriptor.DeclaringType) || method.Targets.Any(target => IsStruct(target.ReceiverType)))) ||
            plan.Fields.Values.Any(field => !field.Definition.IsStatic && IsStruct(field.DeclaringType));
    }

    private bool IsStruct(CliTypeIdentity type) =>
        type.StackKind == CliValueKind.ValueType && _nullableTypes.Resolve(type) is null;
}
