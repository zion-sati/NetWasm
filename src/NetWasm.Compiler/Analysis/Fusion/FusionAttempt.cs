// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

// The body with one more fusion, or null where none stays, and the most instructions one of its steps brought in.
internal readonly record struct FusionAttempt(CilMethodBody? Fused, int BroughtIn);
