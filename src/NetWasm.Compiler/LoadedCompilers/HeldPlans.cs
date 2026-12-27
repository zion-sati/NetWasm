// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.LoadedCompilers;

/// <summary>
/// The plans of a kept compile, which take long to decode. An edit of bodies keeps the bytes of the compile before it as they are
/// (<see cref="HeldUnitKeptCompileCommitter"/>), so they are its plans from then on.
/// </summary>
internal sealed class HeldPlans(Guid compile, UnitPlans plans)
{
    public Guid Compile { get; set; } = compile;

    public UnitPlans Plans { get; } = plans ?? throw new ArgumentNullException(nameof(plans));
}
