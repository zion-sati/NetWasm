// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.FastEdits.Files;

namespace NetWasm.FastEdits.Builds;

internal interface IInputStateFinder
{
    /// <summary>The states of the files as the build read them, or <see cref="FileState.Unknown"/>, which makes the process ask for another build.</summary>
    ImmutableDictionary<string, FileState> Find(InputsNote note, IEnumerable<string> paths);
}
