// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Hosting.Generation;

/// <summary>Writes where an import's result goes, from the address of the record that holds it.</summary>
public sealed class ResultHostAddressWriter : IHostAddressWriter
{
    private readonly IHostAddressWriter _records;
    private readonly HostInteropStatusAbi _status;

    public ResultHostAddressWriter(IHostAddressWriter records, HostInteropStatusAbi status)
    {
        _records = records ?? throw new ArgumentNullException(nameof(records));
        _status = status ?? throw new ArgumentNullException(nameof(status));
    }

    public string Write(string value) => _status.ScalarResultOffset == 0
        ? _records.Write(value)
        : $"({_records.Write(value)}) + {_status.ScalarResultOffset}";
}
