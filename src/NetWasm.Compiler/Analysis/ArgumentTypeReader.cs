// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IArgumentTypeReader
{
    // The type an argument of the method instance is declared with: an instance method's receiver is the class that
    // declares the method or the address of a struct; any other argument its parameter type in the instance's
    // signature. Null past the signature.
    CliTypeIdentity? Read(MethodInstanceModel method, int argument);
}

internal sealed class ArgumentTypeReader : IArgumentTypeReader
{
    public CliTypeIdentity? Read(MethodInstanceModel method, int argument)
    {
        ArgumentNullException.ThrowIfNull(method);
        if (argument == 0 && !method.Definition.IsStatic)
        {
            var declaring = method.DeclaringType;
            return declaring.IsValueType ? CliTypeIdentity.ManagedByReference(declaring) : declaring;
        }
        var parameter = argument - method.FirstParameterArgument;
        var parameters = method.Signature.ParameterSignatureTypes;
        return (uint)parameter < (uint)parameters.Length ? parameters[parameter] : null;
    }
}
