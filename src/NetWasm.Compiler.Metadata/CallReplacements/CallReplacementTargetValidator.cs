// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection;
using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata.CallReplacements;

internal sealed class CallReplacementTargetValidator : ICallReplacementTargetValidator
{
    public void Validate(CallReplacementMethod name, CallReplacementMethodDefinition target)
    {
        var reader = target.Assembly.Reader;
        var method = reader.GetMethodDefinition(target.Handle);
        if (!method.Attributes.HasFlag(MethodAttributes.Static))
            throw InvalidCallReplacementException.Create(name, "the called method must be static");
        // A nested type's generic parameters repeat its declaring types'.
        if (method.GetGenericParameters().Count != 0 ||
            reader.GetTypeDefinition(method.GetDeclaringType()).GetGenericParameters().Count != 0)
        {
            throw InvalidCallReplacementException.Create(name, "the called method and its type must not be generic");
        }
        if ((method.Attributes & MethodAttributes.MemberAccessMask) != MethodAttributes.Public ||
            !IsPublic(reader, method.GetDeclaringType()))
        {
            throw InvalidCallReplacementException.Create(name, "the called method and its type must be public");
        }
    }

    private static bool IsPublic(MetadataReader reader, TypeDefinitionHandle handle)
    {
        for (; !handle.IsNil; handle = reader.GetTypeDefinition(handle).GetDeclaringType())
        {
            if ((reader.GetTypeDefinition(handle).Attributes & TypeAttributes.VisibilityMask) is not
                (TypeAttributes.Public or TypeAttributes.NestedPublic))
            {
                return false;
            }
        }
        return true;
    }
}
