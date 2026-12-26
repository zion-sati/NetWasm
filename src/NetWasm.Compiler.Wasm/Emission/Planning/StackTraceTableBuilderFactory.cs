// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core.Numbering;

namespace NetWasm.Compiler.Wasm.Emission.Planning;

internal sealed class StackTraceTableBuilderFactory(IEditedSymbolPlanner edited, IMovedLineNamer moved) : IStackTraceTableBuilderFactory
{
    private readonly IEditedSymbolPlanner _edited = edited ?? throw new ArgumentNullException(nameof(edited));
    private readonly IMovedLineNamer _moved = moved ?? throw new ArgumentNullException(nameof(moved));

    public IStackTraceTableBuilder Create(StackTraceNumbers? running) =>
        running is null ? new StartingStackTraceTableBuilder() : new RunningStackTraceTableBuilder(running, _edited, _moved);
}
