// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.MethodLookups;

// The receiver's type, then its base types, the ones a lookup walks.
internal interface ILookupTypeChainReader
{
    IEnumerable<CliTypeIdentity> Read(CliTypeIdentity runtimeType);
}
