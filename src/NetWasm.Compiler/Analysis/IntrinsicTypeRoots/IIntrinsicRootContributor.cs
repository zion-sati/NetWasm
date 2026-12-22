// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.IntrinsicTypeRoots;

internal interface IIntrinsicRootContributor
{
    // Adds to the roots what one kind of runtime intrinsic needs, when the demands ask for it.
    void Contribute(IntrinsicRootSources sources, RuntimeIntrinsicTypeRoots roots);
}
