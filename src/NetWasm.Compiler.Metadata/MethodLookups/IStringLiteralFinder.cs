// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata.MethodLookups;

internal interface IStringLiteralFinder
{
    // Whether an assembly's code has one of the texts as a string literal.
    bool Finds(MetadataReader assembly, IReadOnlySet<string> texts);
}
