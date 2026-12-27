// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ProgramCopies;

/// <summary>A file of a program, and its name in the folder of the program's copy. The name may start with folders of its own.</summary>
internal readonly record struct CopiedFile(string Source, string Name);
