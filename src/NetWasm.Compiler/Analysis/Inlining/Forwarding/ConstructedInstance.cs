// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Inlining.Forwarding;

// The caller's local a constructor called by newobj builds its value in, and the store that would have received the
// value, which the construction replaces; null when the value is pushed.
internal readonly record struct ConstructedInstance(int Local, int? Store);
