// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.AddressTakenValues.ArgumentLoads;

// A load of a variable, and the instruction it can go before instead.
internal sealed record MovedLoad(int Load, int Before);
