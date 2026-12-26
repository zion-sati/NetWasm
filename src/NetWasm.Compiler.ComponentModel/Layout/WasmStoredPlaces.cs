// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.ComponentModel.Layout;

/// <summary>
/// The places a loop stores to, and whether each is the only store that may write its bytes.
/// </summary>
/// <remarks>
/// Two addresses with one root lie a known distance apart, modulo the address width: an access that does not trap ends
/// inside memory, so its address did not wrap. Addresses with two roots may be one, so a loop that stores through two
/// has no place of its own.
/// </remarks>
internal sealed class WasmStoredPlaces
{
    private const int WidestStore = 8;

    private readonly bool _is64;
    private readonly bool _oneRoot = true;
    private readonly int _root;
    // By the first byte: the widest store there and the store all of them equal, null when they differ.
    private readonly Dictionary<ulong, (int Width, WasmLoopAccess? Store)> _starts = [];

    public WasmStoredPlaces(IReadOnlyList<WasmLoopAccess> stores, bool is64)
    {
        _is64 = is64;
        if (stores.Count == 0) return;
        _root = stores[0].Root;
        foreach (var store in stores)
        {
            if (store.Root != _root)
            {
                _oneRoot = false;
                return;
            }
            _starts[store.Relative] = _starts.TryGetValue(store.Relative, out var held)
                ? (int.Max(held.Width, store.Memory.Width), held.Store is { } one && one.SamePlaceAs(store) ? one : null)
                : (store.Memory.Width, store);
        }
    }

    // Whether every store of the loop that may write one of the place's bytes writes the whole place, as the access names it.
    public bool Owns(WasmLoopAccess place)
    {
        if (!_oneRoot || place.Root != _root) return false;
        if (!_starts.TryGetValue(place.Relative, out var own) || own.Store is not { } store || !store.SamePlaceAs(place)) return false;
        for (var distance = 1 - WidestStore; distance < place.Memory.Width; distance++)
        {
            if (distance != 0 && _starts.TryGetValue(At(place.Relative, distance), out var near) && distance + near.Width > 0) return false;
        }
        return true;
    }

    // Whether the store leaves the place's bytes alone.
    public static bool Apart(WasmLoopAccess store, WasmLoopAccess place, bool is64)
    {
        if (store.Root != place.Root) return false;
        var after = Wrapped(store.Relative - place.Relative, is64);
        var before = Wrapped(place.Relative - store.Relative, is64);
        return after >= (ulong)place.Memory.Width && before >= (ulong)store.Memory.Width;
    }

    public static ulong Wrapped(ulong address, bool is64) => is64 ? address : (uint)address;

    private ulong At(ulong start, int distance) => Wrapped(start + (ulong)(long)distance, _is64);
}
