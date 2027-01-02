// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>Writes a declaration as <see cref="UnitModelWriter.Method"/> begins, so one can be read of a <see cref="UnitMethodInstance"/> too.</summary>
internal static class UnitDeclarationCodec
{
    public static UnitDeclaration Of(MethodInstanceModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        return new(method.Definition.Key, method.DeclaringType, method.MethodArguments, method.Signature);
    }

    public static void Write(UnitModelWriter writer, UnitDeclaration declaration)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(declaration);
        writer.Entity(declaration.Definition);
        writer.Type(declaration.DeclaringType);
        writer.Types(declaration.MethodArguments);
        writer.Signature(declaration.Signature);
    }

    public static UnitDeclaration Decode(byte[] encoding) => Read(new UnitModelReader(encoding, new NoMethods(), new NoFields()));

    public static UnitDeclaration Read(UnitModelReader reader)
    {
        ArgumentNullException.ThrowIfNull(reader);
        return new(reader.Entity(), reader.Type()!, reader.Types(), reader.Signature());
    }
}
