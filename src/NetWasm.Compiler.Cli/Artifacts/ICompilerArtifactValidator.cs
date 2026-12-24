// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Cli.Artifacts;

internal interface ICompilerArtifactValidator
{
    // Fails unless the compilation and the paths agree: native import facts present, native callback support valid and
    // given a runtime layout to name its object file, and no two output paths the same.
    void Validate(CompilerArtifactWriteRequest request);
}
