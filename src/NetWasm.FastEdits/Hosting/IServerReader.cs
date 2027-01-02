// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Threading.Channels;
using System.Threading.Tasks;

namespace NetWasm.FastEdits.Hosting;

internal interface IServerReader
{
    // Until the server closes its end, which completes the channel. So does a message that this process does not know, with a failure.
    Task ReadAsync(ChannelWriter<ServerMessage> messages);
}
