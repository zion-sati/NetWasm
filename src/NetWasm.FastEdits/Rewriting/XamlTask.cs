// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.FastEdits.Rewriting;

/// <summary>How the build ran Avalonia's step, which compiles XAML into the program's assembly.</summary>
/// <param name="File">The assembly of its task.</param>
/// <param name="Values">The task's parameters of one value, by their names, without those that the build left empty.</param>
/// <param name="Files">Its parameters that are lists of files, as full paths. The program's assembly is in neither.</param>
internal sealed record XamlTask(string File, ImmutableDictionary<string, string> Values, ImmutableDictionary<string, ImmutableArray<string>> Files);
