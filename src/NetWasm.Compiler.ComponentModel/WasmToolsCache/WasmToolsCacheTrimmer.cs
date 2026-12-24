// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using System.Linq;

namespace NetWasm.Compiler.ComponentModel.WasmToolsCache;

// The directory is held to a capacity: once it holds more, the least recently used entries are removed until three
// quarters of the capacity remain.
internal sealed class WasmToolsCacheTrimmer(string directory, long capacity) : IWasmToolsCacheTrimmer
{
    private readonly string _directory = !string.IsNullOrWhiteSpace(directory)
        ? directory
        : throw new ArgumentException("The wasm-tools cache needs a directory.", nameof(directory));
    private readonly long _capacity = capacity > 0
        ? capacity
        : throw new ArgumentOutOfRangeException(nameof(capacity), capacity, "The wasm-tools cache needs a positive capacity.");

    public void Trim() => WasmToolsCacheFailures.Tolerate(() =>
    {
        var files = new DirectoryInfo(_directory).EnumerateFiles("*", SearchOption.AllDirectories).ToList();
        var total = files.Sum(file => file.Length);
        if (total <= _capacity)
        {
            return;
        }
        var target = _capacity / 4 * 3;
        foreach (var file in files.OrderBy(file => file.LastWriteTimeUtc))
        {
            if (total <= target)
            {
                break;
            }
            // Delete invalidates the file's cached length, so it is read first.
            var length = file.Length;
            if (WasmToolsCacheFailures.Tolerate(file.Delete))
            {
                total -= length;
            }
        }
    });
}
