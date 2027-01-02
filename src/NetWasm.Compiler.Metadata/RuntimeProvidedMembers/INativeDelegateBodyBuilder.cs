// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers;

// The bodies the compiler gives NativeFunctionPointerWrapper's methods, or null for one that keeps its own.
internal interface INativeDelegateBodyBuilder
{
    CilMethodBody? Build(MethodInstanceModel method);
}
