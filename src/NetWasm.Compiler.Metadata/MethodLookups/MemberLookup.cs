// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Metadata.MethodLookups;

/// <summary>A lookup of a type's members by name: the method of System.Type that does it, and the names looked for.</summary>
public sealed record MemberLookup(string Operation, IReadOnlySet<string> Names)
{
    public const string Method = "GetMethod", Field = "GetField";
}
