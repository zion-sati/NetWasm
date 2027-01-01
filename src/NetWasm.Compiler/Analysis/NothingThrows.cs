// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// For a program without a throw or a catch whose failed checks stop it.
internal sealed class NothingThrows : INonThrowingInstructionClassifier
{
    public bool Classify(CilOperation operation) => true;
}
