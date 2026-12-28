// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using System.Runtime.InteropServices;

namespace NetWasm.FastEdits.Checks;

/// <summary>
/// On macOS .NET names only the program of a process as its modules. The system's loader names all, but one at a time by its place in
/// the list, and any thread may load or unload one meanwhile. So the list counts only once it was the same twice in a row.
/// </summary>
internal sealed class DyldModuleReader(Func<uint> count, Func<uint, nint> name) : INativeModuleReader
{
    private const int MostReadings = 10;

    private readonly Func<uint> _count = count ?? throw new ArgumentNullException(nameof(count));
    private readonly Func<uint, nint> _name = name ?? throw new ArgumentNullException(nameof(name));

    public ImmutableArray<string> Read()
    {
        try
        {
            var last = ReadOnce();
            for (var reading = 1; reading < MostReadings; reading++)
            {
                var now = ReadOnce();
                if (now.SequenceEqual(last)) return [.. now.OfType<string>()];
                last = now;
            }
        }
        // There is no such loader or function.
        catch (TypeLoadException)
        {
        }
        return [];
    }

    private ImmutableArray<string?> ReadOnce()
    {
        var names = ImmutableArray.CreateBuilder<string?>();
        // Each name is copied at once. There is none at a place that is gone.
        for (var (index, all) = (0u, _count()); index < all; index++) names.Add(Marshal.PtrToStringUTF8(_name(index)));
        return names.DrainToImmutable();
    }
}
