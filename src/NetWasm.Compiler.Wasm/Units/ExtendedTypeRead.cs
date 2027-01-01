// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>The types that the last compile listed and those that edits have added to them.</summary>
internal sealed class ExtendedTypeRead(IWholeRead<IReadOnlyList<CliTypeIdentity>> listed, ImmutableArray<CliTypeIdentity> added) : IWholeRead<IReadOnlyList<CliTypeIdentity>>
{
    private readonly IWholeRead<IReadOnlyList<CliTypeIdentity>> _listed = listed ?? throw new ArgumentNullException(nameof(listed));

    public IReadOnlyList<CliTypeIdentity> Read() => added.IsEmpty ? _listed.Read() : [.. _listed.Read(), .. added];
}
