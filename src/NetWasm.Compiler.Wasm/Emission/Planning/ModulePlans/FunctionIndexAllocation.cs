// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Wasm.Emission.Planning.ModulePlans;

// The index of each function the module imports or defines, and the one after the last, where its helpers start.
internal sealed record FunctionIndexAllocation(FunctionIndexMap Indices, int EndIndex);
