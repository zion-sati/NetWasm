// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.MethodLookups;

// The properties a class declares of the lookup's name, that its flags find.
internal interface IDeclaredPropertyReader
{
    ImmutableArray<LookupMember> Read(CliTypeIdentity type, MemberLookup lookup);
}
