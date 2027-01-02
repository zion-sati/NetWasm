// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Hosting.Generation;

public sealed class HostArgumentWriter : IHostArgumentWriter
{
    private readonly IHostArgumentLifter _lifter;

    public HostArgumentWriter(IHostArgumentLifter lifter) =>
        _lifter = lifter ?? throw new ArgumentNullException(nameof(lifter));

    public HostArguments Write(ImmutableArray<string> types)
    {
        var arguments = types.Select((type, index) => _lifter.Lift(type, HostArgumentName.Of(index))
            ?? throw new InvalidOperationException($"A generated host does not take a '{type}' argument.")).ToArray();
        return new([.. arguments.SelectMany(argument => argument.Names)],
            new(string.Join(", ", arguments.Select(argument => argument.Value.Code)),
                [.. arguments.SelectMany(argument => argument.Value.Helpers)]));
    }
}
