// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Metadata.Inputs;

/// <summary>
/// An assembly's file as it was before an edit took types away, which the running program may still have objects of: the edited
/// file no longer says what they were.
/// </summary>
/// <param name="Assembly">The assembly's name.</param>
/// <param name="Content">The fingerprint of its bytes.</param>
/// <param name="Bytes">The whole file: which definitions are the same in two builds shows in the code too.</param>
/// <param name="Types">The tokens of the types it was the last to have, while they are gone.</param>
public sealed record OlderImage(string Assembly, InputFingerprint Content, ImmutableArray<byte> Bytes, ImmutableArray<int> Types);
