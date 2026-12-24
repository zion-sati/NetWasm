// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Hosting.Generation;

public sealed class HostStatusLineWriter : IHostStatusLineWriter
{
    private readonly HostInteropStatusAbi _status;

    public HostStatusLineWriter(HostInteropStatusAbi status) =>
        _status = status ?? throw new ArgumentNullException(nameof(status));

    public string Write(ImmutableArray<string> names, string body) =>
        $"({string.Join(", ", names)}) => {{ try {{ {body}; return {_status.SuccessStatus}; }} catch (error) {{ host.errors.captureThrow(error); return {_status.HostFailureStatus}; }} }}";
}
