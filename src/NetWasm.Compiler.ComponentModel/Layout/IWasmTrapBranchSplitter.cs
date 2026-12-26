// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Layout;

public interface IWasmTrapBranchSplitter
{
    WasmTrapBranchSplitResult Split(byte[] coreModule);
}

// The module and how many joined conditions were split; a module with none comes back as it is.
public sealed record WasmTrapBranchSplitResult(byte[] Module, int Splits);
