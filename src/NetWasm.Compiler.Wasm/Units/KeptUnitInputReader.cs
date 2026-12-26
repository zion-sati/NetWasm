// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Wasm.Units;

internal sealed class KeptUnitInputReader(UnitStore store) : IKeptUnitInputReader
{
    private readonly UnitStore _store = store ?? throw new ArgumentNullException(nameof(store));

    public UnitFingerprint? Read(string identity) =>
        _store.Find(identity) is { } location ? _store.Segments[location.Segment]!.Record(location.Offset).Input : null;
}
