// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ConstrainedCalls;

internal interface IInheritedToStringFinder
{
    // The by-reference helper that answers for a value type's ToString it inherits, or null when the site is no such call.
    MethodInstanceModel? Find(ConstrainedCallSite site);
}
