// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;

// A field read of a call's result from the local it was stored into: the push of the local's address, the ldfld and its
// lane.
internal readonly record struct CallResultRead(int Address, int Load, int Lane);
