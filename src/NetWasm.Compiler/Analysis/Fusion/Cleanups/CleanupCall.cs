// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Cleanups;

// A planned call in a finally handler on the object a local holds, by its offset.
internal readonly record struct CleanupCall(int Offset, int Local, MethodInstanceModel Method);
