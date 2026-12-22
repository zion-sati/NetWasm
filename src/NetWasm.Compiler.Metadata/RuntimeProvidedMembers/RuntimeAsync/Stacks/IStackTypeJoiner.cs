// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Stacks;

// Joins the types two paths give one stack slot; null when they have none in common.
internal interface IStackTypeJoiner
{
    CliTypeIdentity? Join(CliTypeIdentity? left, CliTypeIdentity? right);
}
