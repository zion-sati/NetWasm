// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.StateMachines;

internal interface INopFreeBodyBuilder
{
    // The method's body without its nops, except those just before a protected block's boundary.
    CilMethodBody Build(MethodInstanceModel method, CilMethodBody body);
}
