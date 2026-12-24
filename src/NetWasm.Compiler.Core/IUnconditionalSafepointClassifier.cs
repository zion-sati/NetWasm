// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Core;

// Tells whether an instruction may collect whatever it names, so its roots are always decided at it.
public interface IUnconditionalSafepointClassifier
{
    bool RequiresRootDecision(CilInstruction instruction);
}
