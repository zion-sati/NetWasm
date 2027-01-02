// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Tests.Units;

internal static class GivenAnswer
{
    internal static UnitAnswer Of(ulong first, ulong second, params ProgramNumber[] numbers) => new(new(first, second), [.. numbers]);
}
