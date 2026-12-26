// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Optimization;

// Whether a method with try blocks is inlined where the inlining policy would take it without them. No level enables it:
// inlined, the blocks stop the passes that take only methods without exception regions, so it pays only where
// they go away again.
public enum ProtectedMethodInliningPolicy
{
    Disabled,
    Enabled,
}
