// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal sealed class CreateSpanTargetReader : ICreateSpanTargetReader
{
    public CreateSpanTarget? Read(MethodInstanceModel? target)
    {
        if (target is null)
        {
            return null;
        }

        var coreAssembly = target.Definition.Key.Assembly;
        if (!coreAssembly.Equals(target.DeclaringType.Assembly))
        {
            return null;
        }
        if (target.DeclaringType.CoreLibFullName != "System.Runtime.CompilerServices.RuntimeHelpers")
        {
            return null;
        }
        if (target.Definition.Name != "CreateSpan")
        {
            return null;
        }
        if (!target.Definition.IsStatic)
        {
            return null;
        }
        if (!target.Definition.IsPublic)
        {
            return null;
        }
        if (target.Definition.GenericArity != 1)
        {
            return null;
        }
        if (target.MethodArguments.Length != 1)
        {
            return null;
        }
        var elementType = target.MethodArguments[0];
        if (elementType.ContainsGenericParameters)
        {
            return null;
        }
        if (target.Signature.ParameterSignatureTypes.Length != 1)
        {
            return null;
        }
        var handleType = target.Signature.ParameterSignatureTypes[0];
        if (!coreAssembly.Equals(handleType.Assembly))
        {
            return null;
        }
        if (handleType.FullName != "System.RuntimeFieldHandle")
        {
            return null;
        }
        var returnType = target.Signature.ReturnSignatureType;
        if (!ReadOnlySpanElements.TryGetReadOnlySpanElement(returnType, out var returnElement))
        {
            return null;
        }
        if (!coreAssembly.Equals(returnType.ElementType!.Assembly))
        {
            return null;
        }
        if (!elementType.Equals(returnElement))
        {
            return null;
        }

        return new(returnType, elementType);
    }
}
