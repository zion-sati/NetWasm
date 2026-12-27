// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Threading.Channels;
using System.Threading.Tasks;

namespace NetWasm.FastEdits.Hosting;

internal interface ISessionHost
{
    // Until the server says no more.
    Task RunAsync(ChannelReader<ServerMessage> messages);
}
