// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>
/// The answers the edited methods' own facts give, in front of the last compile's. The dictionary stays open: each root
/// map joins it as it is planned.
/// </summary>
internal sealed record EditedAnswers(Dictionary<(UnitQueryKind Kind, string Key), object> ByQuery);
