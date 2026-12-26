// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata.Inputs.Definitions;

/// <summary>Names a definition by the token the compiler knows it by.</summary>
internal sealed class TokenDefinitionNamer(DefinitionTokens tokens) : IDefinitionNamer
{
    private readonly DefinitionTokens _tokens = tokens ?? throw new ArgumentNullException(nameof(tokens));

    public UInt128 Name(EntityHandle definition) => (uint)_tokens.Of(definition);
}
