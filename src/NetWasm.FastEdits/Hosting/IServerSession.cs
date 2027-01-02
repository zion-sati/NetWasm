// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Threading.Tasks;

namespace NetWasm.FastEdits.Hosting;

internal interface IServerSession
{
    // Until the server says no more, and little longer than that.
    Task RunAsync();
}
