// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.InterfaceMembers;

internal sealed class VariantDeclarationReader(
    IInterfaceMapReader interfaceMaps,
    ITypeRelationshipClassifier relationships,
    IMethodArgumentBinder arguments) : IVariantDeclarationReader
{
    private readonly IInterfaceMapReader _interfaceMaps = interfaceMaps ?? throw new ArgumentNullException(nameof(interfaceMaps));
    private readonly ITypeRelationshipClassifier _relationships =
        relationships ?? throw new ArgumentNullException(nameof(relationships));
    private readonly IMethodArgumentBinder _arguments = arguments ?? throw new ArgumentNullException(nameof(arguments));

    public IEnumerable<MethodInstanceModel> Read(CliTypeIdentity type, MethodInstanceModel declaration)
    {
        yield return declaration;
        var called = declaration.DeclaringType;
        if (called.Shape != CliTypeShape.GenericInstantiation)
            yield break;
        foreach (var implemented in _interfaceMaps.Read(type))
        {
            if (implemented.Shape == CliTypeShape.GenericInstantiation &&
                implemented.ElementType!.Equals(called.ElementType) &&
                !implemented.Equals(called) &&
                _relationships.Classify(implemented, called).IsAssignmentCompatible)
            {
                yield return _arguments.Bind(declaration with { DeclaringType = implemented }, declaration.MethodArguments);
            }
        }
    }
}
