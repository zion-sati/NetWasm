// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.MethodLookups;

// Whether a binder could pass an argument of the constant type to the parameter.
internal interface ILookupArgumentMatcher
{
    bool Matches(CliTypeIdentity parameter, CliTypeIdentity argument);
}
