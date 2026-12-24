// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Splitting;

namespace NetWasm.Compiler.Pipeline.Stages;

/// <summary>The module as emission wrote it, and as code splitting cut it.</summary>
internal sealed record EmittedCompilation(CompilationEmission Emission, byte[] ApplicationModule, ImmutableArray<CodeSplittingPiece> Pieces);
