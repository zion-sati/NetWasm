// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Core;

public interface IReplaceableMethodClassifier
{
    // Whether a patch may give the method another body while the program runs, so that no caller may rely on what its body
    // does now.
    bool IsReplaceable(MethodDefinitionModel method);
}
