// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ComponentModel.Merging;

namespace NetWasm.Compiler.ComponentModel.SimilarFunctions;

public sealed class WasmSimilarFunctionFinder(IWasmFunctionShapeReader shapes) : IWasmSimilarFunctionFinder
{
    private readonly IWasmFunctionShapeReader _shapes = shapes ?? throw new ArgumentNullException(nameof(shapes));

    public IReadOnlyList<WasmSimilarFunctions> Find(byte[] coreModule, IReadOnlyList<uint> functionTypes)
    {
        ArgumentNullException.ThrowIfNull(coreModule);
        ArgumentNullException.ThrowIfNull(functionTypes);
        var parsed = WasmMergeModule.Parse(new WasmMergeInput("core module", coreModule));
        var groups = new Dictionary<byte[], List<WasmFunctionCopy>>(new ArrayContentComparer<byte>());
        var ordered = new List<(uint Type, List<WasmFunctionCopy> Copies)>();
        for (var function = 0; function < parsed.Bodies.Count; function++)
        {
            // An instruction the reader does not know stops the build here, as it would in the edits of the final code
            // that follow, which read every body with the same reader.
            var shape = _shapes.Read(coreModule, parsed.Bodies[function], functionTypes);
            var type = parsed.Functions[function];
            byte[] key = [.. BitConverter.GetBytes(type), .. shape.Skeleton];
            if (!groups.TryGetValue(key, out var copies))
            {
                groups.Add(key, copies = []);
                ordered.Add((type, copies));
            }
            copies.Add(new(function, parsed.Bodies[function], shape.Places));
        }
        return [.. ordered.Where(static group => group.Copies.Count > 1)
            .Select(static group => new WasmSimilarFunctions(group.Type, group.Copies))];
    }
}
