// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.CompositeFormats.FormatCalls;

internal sealed class FormatShapeReader : IFormatShapeReader
{
    private const int MaximumArguments = 3;

    // A static, non-virtual, non-generic method returning a string, or StringBuilder's instance AppendFormat, of an
    // optional IFormatProvider, a string and one to three objects or an array of objects. A static virtual one answers
    // by the type its constrained. prefix names.
    public CompositeFormatCall? Read(MethodInstanceModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        var definition = method.Definition;
        var parameters = definition.Signature.ParameterSignatureTypes;
        var builder = !definition.IsStatic && definition.Name == "AppendFormat" && IsBuilder(method.DeclaringType) &&
            IsBuilder(definition.Signature.ReturnSignatureType);
        if (!(definition.IsStatic || builder) || definition.IsVirtual || definition.GenericArity != 0 ||
            !method.DeclaringType.TypeArguments.IsEmpty || parameters.Length < 2 ||
            !(builder || IsString(definition.Signature.ReturnSignatureType)))
        {
            return null;
        }
        return Classify(parameters) is { } call ? call with { Builder = builder } : null;
    }

    private static CompositeFormatCall? Classify(ImmutableArray<CliTypeIdentity> parameters)
    {
        var provider = parameters[0].FullName == "System.IFormatProvider";
        var first = provider ? 2 : 1;
        if (parameters.Length - first is < 1 or > MaximumArguments || !IsString(parameters[first - 1]))
        {
            return null;
        }
        if (parameters.Length - first == 1 &&
            parameters[first] is { Shape: CliTypeShape.SzArray, ElementType.CanonicalName: "primitive:object" })
        {
            return new CompositeFormatCall(0, provider, Params: true);
        }
        for (var index = first; index < parameters.Length; index++)
        {
            if (parameters[index].CanonicalName != "primitive:object")
            {
                return null;
            }
        }
        return new CompositeFormatCall(parameters.Length - first, provider);
    }

    private static bool IsString(CliTypeIdentity type) => type.CanonicalName == "primitive:string";

    private static bool IsBuilder(CliTypeIdentity type) => type.FullName == "System.Text.StringBuilder";
}
