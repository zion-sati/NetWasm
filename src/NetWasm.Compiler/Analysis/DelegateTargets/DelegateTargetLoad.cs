// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.DelegateTargets;

// A known delegate's target loaded into a local: Start loads the argument that holds the delegate, Read reads the target
// from it, and Store stores it to the local. Other instructions may stand between Read and Store, with the target on the
// stack under their values.
internal readonly record struct DelegateTargetLoad(int Start, int Read, int Store, int Argument, int Local);
