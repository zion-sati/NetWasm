// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Loops.Elementwise;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

// The first reader's that takes the body.
internal sealed class GuardedBodyReaders(IReadOnlyList<IGuardedBodyReader> readers) : IGuardedBodyReader
{
    private readonly IReadOnlyList<IGuardedBodyReader> _readers = readers ?? throw new ArgumentNullException(nameof(readers));

    public GuardedBody? Read(ElementwiseLoopHeader loop, ImmutableArray<CliValueKind> locals) =>
        _readers.Select(reader => reader.Read(loop, locals)).FirstOrDefault(static body => body is not null);
}
