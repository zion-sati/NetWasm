// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Instances;

// Resolves the method whose separate body an instance is, over the same declaring type and method arguments.
internal interface IRuntimeAsyncOwnerResolver
{
    MethodInstanceModel Resolve(MethodInstanceModel body);
}
