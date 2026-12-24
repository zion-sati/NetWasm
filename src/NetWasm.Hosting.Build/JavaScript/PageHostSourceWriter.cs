// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Build.JavaScript;

/// <summary>Leaves the entry to the writer of the host this program gets: the generated one, or the general one.</summary>
internal sealed class PageHostSourceWriter : IPageHostSourceWriter
{
    private readonly IPageHostSourceWriter _general;
    private readonly IPageHostSourceWriter _generated;

    public PageHostSourceWriter(IPageHostSourceWriter general, IPageHostSourceWriter generated)
    {
        _general = general ?? throw new ArgumentNullException(nameof(general));
        _generated = generated ?? throw new ArgumentNullException(nameof(generated));
    }

    public string Write(PageHostEntryRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return (request.ProgramPath is null ? _general : _generated).Write(request);
    }
}
