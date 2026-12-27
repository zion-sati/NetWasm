// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace NetWasm.FastEdits.Edits;

internal interface IEditLoop
{
    // Takes edits until nobody tells of saved files any more, and then gives null. Else it gives what only a normal build puts right.
    Task<Exception?> RunAsync(SessionState state, ChannelReader<FileSaved> saves);
}
