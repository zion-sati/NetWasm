// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.InterfaceMembers;

internal sealed class ExplicitImplementationFinder(
    IMethodImplementationResolver implementations,
    ITypeRelationshipClassifier relationships,
    IMethodArgumentBinder arguments) : IExplicitImplementationFinder
{
    private readonly IMethodImplementationResolver _implementations =
        implementations ?? throw new ArgumentNullException(nameof(implementations));
    private readonly ITypeRelationshipClassifier _relationships =
        relationships ?? throw new ArgumentNullException(nameof(relationships));
    private readonly IMethodArgumentBinder _arguments = arguments ?? throw new ArgumentNullException(nameof(arguments));

    public MethodInstanceModel? Find(CliTypeIdentity type, MethodInstanceModel declaration, bool variant) =>
        _implementations.GetMethodImplementations(type)
            .Where(mapping => Implements(mapping.Declaration, declaration, variant))
            .Select(mapping => _arguments.Bind(mapping.Body, declaration.MethodArguments))
            .FirstOrDefault();

    private bool Implements(MethodInstanceModel implemented, MethodInstanceModel declaration, bool variant)
    {
        if (implemented.Definition.Key != declaration.Definition.Key)
            return false;
        if (variant)
            return _relationships.Classify(implemented.DeclaringType, declaration.DeclaringType).RequiresVariantMethodResolution;
        if (!implemented.DeclaringType.Equals(declaration.DeclaringType))
            return false;
        var signature = _arguments.Bind(implemented, declaration.MethodArguments).Signature;
        return signature.ReturnSignatureType.Equals(declaration.Signature.ReturnSignatureType) &&
            signature.ParameterSignatureTypes.SequenceEqual(declaration.Signature.ParameterSignatureTypes);
    }
}
