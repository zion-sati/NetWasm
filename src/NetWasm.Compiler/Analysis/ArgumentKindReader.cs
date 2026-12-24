// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal sealed class ArgumentKindReader : IArgumentKindReader
{
    public CliValueKind? Read(CilMethodBody body, int index)
    {
        ArgumentNullException.ThrowIfNull(body);
        var signature = body.MethodInstance?.Signature ?? body.Method.Signature;
        var parameter = body.Method.IsStatic ? index : index - 1;
        return parameter >= 0 && parameter < signature.ParameterTypes.Length ? signature.ParameterTypes[parameter] : null;
    }
}
