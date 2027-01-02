// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.InterfaceMembers;

internal interface IStaticInterfaceMethodResolver
{
    // The method a call of a static virtual interface method runs on the type it is constrained to, or null where the type has
    // none.
    MethodInstanceModel? Resolve(CliTypeIdentity type, MethodInstanceModel declaration);
}
