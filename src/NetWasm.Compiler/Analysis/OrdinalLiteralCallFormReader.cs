// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal sealed class OrdinalLiteralCallFormReader(ICalledMethodResolver calledMethods) : IOrdinalLiteralCallFormReader
{
    // The core library's OrdinalLiteralComparison values.
    private const int EqualComparison = 0;
    private const int InstanceEqualComparison = 1;
    private const int StartsWithComparison = 2;
    private const int EndsWithComparison = 3;

    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));

    public OrdinalLiteralCallForm? Read(CilInstruction instruction)
    {
        if (instruction.Operation is not (CilOperation.Call or CilOperation.CallVirtual) ||
            _calledMethods.Resolve(instruction) is not { DeclaringType.CanonicalName: "primitive:string" } method)
        {
            return null;
        }
        var definition = method.Definition;
        var parameters = definition.Signature.ParameterSignatureTypes;
        if (parameters.IsEmpty || definition.Signature.ReturnSignatureType.CanonicalName != "primitive:bool")
        {
            return null;
        }
        var ordinal = parameters[^1].FullName == "System.StringComparison";
        var strings = parameters.Length - (ordinal ? 1 : 0);
        if (strings + (definition.IsStatic ? 0 : 1) != 2 ||
            parameters.Take(strings).Any(static parameter => parameter.CanonicalName != "primitive:string"))
        {
            return null;
        }
        return (definition.Name, definition.IsStatic) switch
        {
            ("op_Equality", true) => new(EqualComparison, EqualComparison, false, false),
            ("op_Inequality", true) => new(EqualComparison, EqualComparison, false, true),
            ("Equals", true) => new(EqualComparison, EqualComparison, ordinal, false),
            ("Equals", false) => new(InstanceEqualComparison, EqualComparison, ordinal, false),
            ("StartsWith", false) when ordinal => new(StartsWithComparison, null, true, false),
            ("EndsWith", false) when ordinal => new(EndsWithComparison, null, true, false),
            _ => null,
        };
    }
}
