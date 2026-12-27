// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;

namespace NetWasm.Compiler.Metadata.MethodLookups;

internal sealed class StringLiteralFinder : IStringLiteralFinder
{
    public bool Finds(MetadataReader assembly, IReadOnlySet<string> texts)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        ArgumentNullException.ThrowIfNull(texts);
        for (var literal = MetadataTokens.UserStringHandle(0); ;)
        {
            literal = assembly.GetNextHandle(literal);
            if (literal.IsNil) return false;
            if (texts.Contains(assembly.GetUserString(literal))) return true;
        }
    }
}
