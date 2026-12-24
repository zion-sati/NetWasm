// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Stacks;

// Reads the type of the value an instruction pushes, from what it popped; null where this does not follow the producer.
internal interface IPushedTypeReader
{
    CliTypeIdentity? Read(MethodInstanceModel method, CilMethodBody body, CilInstruction instruction,
        ImmutableArray<CliTypeIdentity?> popped);
}
