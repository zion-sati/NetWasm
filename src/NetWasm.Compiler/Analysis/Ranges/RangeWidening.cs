// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0


namespace NetWasm.Compiler.Analysis.Ranges;

// How a join treats a bound that grew: kept, sent to a nearby bound of the joined states, or to its type's limit.
internal enum RangeWidening { None, Thresholds, Limits }
