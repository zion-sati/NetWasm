// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>Encodes instantiations of methods, for a later compile to analyze them again.</summary>
internal static class UnitMethodInstanceCodec
{
    public static UnitMethodInstance Encode(MethodInstanceModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        var writer = UnitModelWriter.Rent();
        try
        {
            writer.Method(method);
            return new(method.Definition.Key, writer.ToArray());
        }
        finally
        {
            UnitModelWriter.Return(writer);
        }
    }

    public static MethodInstanceModel Decode(UnitMethodInstance instance, IMethodRepository methods, IFieldRepository fields)
    {
        ArgumentNullException.ThrowIfNull(instance);
        ArgumentNullException.ThrowIfNull(methods);
        ArgumentNullException.ThrowIfNull(fields);
        return new UnitModelReader(instance.Encoding, methods, fields).Method();
    }
}
