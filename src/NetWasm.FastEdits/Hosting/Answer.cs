// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.FastEdits.Hosting;

/// <summary>What the development server hears.</summary>
/// <param name="NeedsBuild">The page may lack a saved file, or have something that a build would not give it.</param>
/// <param name="Lines">For the user.</param>
internal sealed record Answer(AnswerKind Kind, bool NeedsBuild, ImmutableArray<string> Lines);
