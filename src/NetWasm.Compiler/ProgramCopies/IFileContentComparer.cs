// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.IO;

namespace NetWasm.Compiler.ProgramCopies;

internal interface IFileContentComparer
{
    /// <summary>Whether the rest of both has the same bytes.</summary>
    bool Equal(Stream first, Stream second);
}
