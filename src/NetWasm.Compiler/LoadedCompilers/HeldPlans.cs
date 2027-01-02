// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.LoadedCompilers;

/// <summary>
/// The plans of a kept compile, which take long to decode. Every edit that is served keeps the bytes of the compile before it as they
/// are (<see cref="HeldUnitKeptCompileCommitter"/>), so the plans it was made with are its own from then on.
/// </summary>
internal sealed class HeldPlans(Guid compile, UnitPlans plans)
{
    public Guid Compile { get; set; } = compile;

    public UnitPlans Plans { get; set; } = plans ?? throw new ArgumentNullException(nameof(plans));

    // Those resolved so far over the definitions the plans name.
    public TypeRelationshipKeyCache Keys { get; set; } = new();
}
