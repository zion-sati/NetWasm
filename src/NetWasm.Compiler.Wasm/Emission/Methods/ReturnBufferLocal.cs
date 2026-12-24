// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Wasm.Emission.Methods;

// A value-type local a method builds and returns, kept in the caller's return buffer rather than a frame of its own: the
// local, its load before the ret, and the ret.
internal sealed record ReturnBufferLocal(int Local, int Load, int Return);
