// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Objects;

internal sealed class EnumNumberClassifier(ITypeDefinitionResolver definitions) : IEnumNumberClassifier
{
    private static readonly FrozenSet<string> Numbers = new[]
    {
        "primitive:bool", "primitive:char", "primitive:i1", "primitive:u1", "primitive:i2", "primitive:u2", "primitive:i4", "primitive:u4", "primitive:i8", "primitive:u8",
        "primitive:f4", "primitive:f8",
    }.ToFrozenSet();

    private readonly ITypeDefinitionResolver _definitions = definitions ?? throw new ArgumentNullException(nameof(definitions));

    public bool IsEnumNumber(CliTypeIdentity type)
    {
        ArgumentNullException.ThrowIfNull(type);
        var definition = _definitions.ResolveTypeIdentity(type);
        return Numbers.Contains((definition.IsEnum ? definition.EnumUnderlyingType : type).CanonicalName);
    }
}
