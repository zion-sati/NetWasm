// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.ComponentModel.Raw;

public interface IModuleBuildSectionWriter
{
    /// <summary>Adds one id to the files of a main module and its lazily loaded pieces, which belong together.</summary>
    void Write(string modulePath, ImmutableArray<string> piecePaths);
}
