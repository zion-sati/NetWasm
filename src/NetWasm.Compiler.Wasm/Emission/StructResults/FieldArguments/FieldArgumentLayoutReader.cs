// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;

namespace NetWasm.Compiler.Wasm.Emission.StructResults.FieldArguments;

internal sealed class FieldArgumentLayoutReader(IStructResultClassifier classifier) : IFieldArgumentLayoutReader
{
    private readonly IStructResultClassifier _classifier = classifier ?? throw new ArgumentNullException(nameof(classifier));

    public FieldArgumentLayout Read(MethodDefinitionModel definition, MethodSignatureModel signature)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(signature);
        var argumentParameters = ImmutableArray.CreateBuilder<int>();
        var fieldArguments = ImmutableDictionary.CreateBuilder<int, FieldArgument>();
        var isStatic = definition.IsStatic;
        var parameterTypes = signature.ParameterSignatureTypes;
        var next = signature.ReturnSignatureType.StackKind == CliValueKind.ValueType &&
            _classifier.Classify(signature.ReturnSignatureType) is null ? 1 : 0;
        var count = parameterTypes.Length + (isStatic ? 0 : 1);
        for (var argument = 0; argument < count; argument++)
        {
            var type = argument < (isStatic ? 0 : 1) ? null : parameterTypes[argument - (isStatic ? 0 : 1)];
            if (type is { StackKind: CliValueKind.ValueType, ContainsGenericParameters: false } &&
                _classifier.Classify(type) is { } shape)
            {
                fieldArguments[argument] = new(shape, next);
                argumentParameters.Add(-1);
                next += shape.Results.Length;
            }
            else
            {
                argumentParameters.Add(next++);
            }
        }
        return new(argumentParameters.ToImmutable(), fieldArguments.ToImmutable());
    }
}
