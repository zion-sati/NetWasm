// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

internal sealed class KeptProgramPartWriterFactory : IKeptProgramPartWriterFactory
{
    public ImmutableArray<IKeptProgramPartWriter> Create(IRuntimeIntrinsicRegistry intrinsics)
    {
        ArgumentNullException.ThrowIfNull(intrinsics);
        return
        [
            new KeptStartWriter(), new KeptTypesWriter(), new KeptReflectionWriter(), new KeptCallsWriter(), new KeptMethodFactsWriter(),
            new KeptInteropWriter(), new KeptMethodsWriter(new KeptInstructionSelector(intrinsics), new KeptInstructionWriter(), new KeptBodyWriter(new KeptInstructionWriter())),
        ];
    }
}
