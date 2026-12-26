// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.DelegateTargets;

// The instructions from Start to End, which load a known delegate's target from the argument that holds the delegate and
// store it to the local.
internal readonly record struct DelegateTargetLoad(int Start, int End, int Argument, int Local);
