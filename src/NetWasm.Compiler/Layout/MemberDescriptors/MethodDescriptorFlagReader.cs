// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Layout.MemberDescriptors;

internal sealed class MethodDescriptorFlagReader(ReachableProgram program) : IMethodDescriptorFlagReader
{
    private readonly ReachableProgram _program = program ?? throw new ArgumentNullException(nameof(program));

    public RuntimeMemberDescriptorFlags Read(MethodInstanceModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        var flags = RuntimeMemberDescriptorFlags.None;
        if (method.Definition.IsStatic)
        {
            flags |= RuntimeMemberDescriptorFlags.Static;
        }
        if (method.Definition.IsPublic)
        {
            flags |= RuntimeMemberDescriptorFlags.Public;
        }
        if (method.Definition.GenericArity != 0)
        {
            flags |= RuntimeMemberDescriptorFlags.GenericMethod;
            if (method.MethodArguments.IsEmpty)
            {
                flags |= RuntimeMemberDescriptorFlags.GenericMethodDefinition;
            }
        }
        if (method.DeclaringType.ContainsGenericParameters ||
            method.Signature.ReturnSignatureType.ContainsGenericParameters ||
            method.Signature.ParameterSignatureTypes.Any(type =>
                type.ContainsGenericParameters))
        {
            flags |= RuntimeMemberDescriptorFlags.ContainsGenericParameters;
        }
        if (_program.MemberExecution.Methods.ContainsKey(method.CanonicalName))
        {
            flags |= RuntimeMemberDescriptorFlags.ExpressionExecutable;
        }
        return flags;
    }
}
