// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Globalization;

namespace NetWasm.Compiler.Wasm.Units;

internal sealed class UnitPlansTooLargeException(long length) : Exception(string.Create(CultureInfo.InvariantCulture,
    $"its plans take {length:N0} bytes or more, too much of the memory the compiler may use"));
