// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Core;

// How the instruction tables name an overload of PackedSimd or RelaxedSimd: its name and the kinds of its vector (v),
// pointer (p) and scalar (s) parameters, as in Add(v:i4,v:i4).
internal static class PackedSimdOverloadKey
{
    public static bool TryCreate(MethodDefinitionModel method, out string key)
    {
        key = "";
        if (!method.IsStatic || method.GenericArity != 0) return false;
        var tokens = new List<string>();
        foreach (var parameter in method.Signature.ParameterSignatureTypes)
        {
            var prefix = parameter.Shape switch
            {
                CliTypeShape.GenericInstantiation when
                    parameter.ElementType!.FullName == "System.Runtime.Intrinsics.Vector128`1" => "v:",
                CliTypeShape.UnmanagedPointer => "p:",
                CliTypeShape.Primitive => "s:",
                _ => null,
            };
            var element = Element(parameter);
            if (prefix is null || !element.StartsWith("primitive:", System.StringComparison.Ordinal)) return false;
            tokens.Add(prefix + element["primitive:".Length..]);
        }
        key = $"{method.Name}({string.Join(',', tokens)})";
        return true;
    }

    public static string Element(CliTypeIdentity type) => type.Shape switch
    {
        CliTypeShape.GenericInstantiation when type.TypeArguments is [var element] => element.CanonicalName,
        CliTypeShape.UnmanagedPointer => type.ElementType!.CanonicalName,
        _ => type.CanonicalName,
    };
}
