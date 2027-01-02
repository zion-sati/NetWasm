// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

// What inlining the calls objects are passed to gave: the body, the most instructions the calls of one depth had as written,
// and how deep the calls planned nested, 0 where there was none.
internal readonly record struct PassedObjectInlining(CilMethodBody? Body, int BroughtIn, int Depth);
