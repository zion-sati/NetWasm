// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IKeptUnitStoreOpener
{
    // The units kept in a directory where they are those of the compile; an empty store where they are another's.
    UnitStore Open(string directory, Guid compile);
}
