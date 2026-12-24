// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Symbols;

// Forms the names a type has at run time.
public interface IRuntimeTypeNameFormatter
{
    RuntimeTypeSymbol Format(
        int typeId,
        CliTypeIdentity identity,
        ITypeDefinitionResolver definitions,
        IReadOnlyDictionary<CliTypeIdentity, string> genericParameterNames,
        Func<CliTypeIdentity, string> assemblyName);
}
