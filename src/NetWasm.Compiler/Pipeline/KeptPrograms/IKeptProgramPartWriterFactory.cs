// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

internal interface IKeptProgramPartWriterFactory
{
    // The parts in the order their readers read them. The registry tells the methods the compiler writes itself where they are called.
    ImmutableArray<IKeptProgramPartWriter> Create(IRuntimeIntrinsicRegistry intrinsics);
}
