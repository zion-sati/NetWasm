// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Metadata;

// How the runtime async lowering writes a compile's bodies (IMethodBodyReaderFactory).
// WholeProgramSuspension: whether it may lower a direct await of a method that cannot suspend as a plain call
// (RuntimeAsyncSuspensionFacts), which compiles each method from its callees' bodies too.
// MarksSuspendPaths: whether an await's not-completed path outside the body's loops starts with a call to
// RuntimeAsync.SuspendPath, where the compiler moves the path into a function of its own. Without it no body calls the
// marker, so the program doesn't reach it.
public sealed record RuntimeAsyncLowering(bool WholeProgramSuspension = false, bool MarksSuspendPaths = false);
