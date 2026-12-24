// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Instances;

// Resolves the separate body of a runtime-async method's instance, over the same declaring type and method arguments.
internal interface IRuntimeAsyncBodyResolver
{
    MethodInstanceModel Resolve(MethodInstanceModel method);
}
