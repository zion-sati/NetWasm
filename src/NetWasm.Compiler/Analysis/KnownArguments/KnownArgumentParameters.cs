// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.KnownArguments;

internal static class KnownArgumentParameters
{
    // The declared type of the argument ldarg numbers so in the method; none for an instance method's this.
    internal static CliTypeIdentity? TypeOf(MethodInstanceModel method, int argument)
    {
        var parameter = method.Definition.IsStatic ? argument : argument - 1;
        var types = method.Signature.ParameterSignatureTypes;
        return (uint)parameter < (uint)types.Length ? types[parameter] : null;
    }
}
