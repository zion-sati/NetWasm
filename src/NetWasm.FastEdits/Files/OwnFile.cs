// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.FastEdits.Files;

/// <param name="State">As it was when the content was read.</param>
internal sealed record OwnFile(ImmutableArray<byte> Content, FileState State);
