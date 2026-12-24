// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.CompositeFormats.HexHoles;

// A handler's AppendFormatted call of a primitive integer with an item format, and how many values it takes after the handler.
internal readonly record struct IntegerHole(MethodInstanceModel Method, int Parameters);
