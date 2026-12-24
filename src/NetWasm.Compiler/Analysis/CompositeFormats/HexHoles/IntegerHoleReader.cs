// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.CompositeFormats.ConstantFormats;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.CompositeFormats.HexHoles;

internal sealed class IntegerHoleReader : IIntegerHoleReader
{
    // The handler's AppendFormatted<T>(T, string) or AppendFormatted<T>(T, int, string) for a primitive integer T,
    // with how many values it takes after the handler. A generic method's instance is the call's operand, so every other
    // call is passed over without resolving it.
    public IntegerHole? Read(CilInstruction instruction)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        if (instruction is not { Operation: CilOperation.Call, Operand: CilOperand.MethodInstance { Value: var method } } ||
            method.Definition is not { Name: "AppendFormatted", GenericArity: 1, IsStatic: false } definition ||
            method.DeclaringType.FullName is not { } handler || !InterpolatedHandlers.Helpers.ContainsKey(handler) ||
            method.MethodArguments.Length != 1 ||
            !CompositeFormatValues.PrimitiveIntegers.Contains(method.MethodArguments[0].CanonicalName))
        {
            return null;
        }
        var parameters = definition.Signature.ParameterSignatureTypes;
        return parameters.Length switch
        {
            2 when IsString(parameters[1]) => new(method, 2),
            3 when parameters[1].CanonicalName == "primitive:i4" && IsString(parameters[2]) => new(method, 3),
            _ => null,
        };
    }

    private static bool IsString(CliTypeIdentity type) => type.CanonicalName == "primitive:string";
}
