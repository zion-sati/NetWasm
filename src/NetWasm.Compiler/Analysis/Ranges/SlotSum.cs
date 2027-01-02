// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Analysis.Ranges;

// A slot's value plus a constant, where the sum did not wrap. A class: every value an analysis copies has room for one, and
// hardly any is one.
internal sealed record SlotSum(int Slot, Int128 Added);
