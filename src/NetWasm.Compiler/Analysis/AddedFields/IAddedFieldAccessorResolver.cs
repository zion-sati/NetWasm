// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddedFields;

internal interface IAddedFieldAccessorResolver
{
    // The method of CoreLib's AddedFields that does what a field instruction does, for a field of the type; none for another
    // instruction.
    MethodInstanceModel? Resolve(CilOperation operation, CliTypeIdentity type);
}
