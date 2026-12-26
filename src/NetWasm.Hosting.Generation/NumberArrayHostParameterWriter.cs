// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Hosting.Generation;

/// <summary>Passes a number array as a block of memory the program frees, and its length.</summary>
public sealed class NumberArrayHostParameterWriter : IHostParameterWriter
{
    private readonly IReadOnlyDictionary<string, HostNumberArray> _arrays;
    private readonly HostInteropTargetLayout _layout;

    public NumberArrayHostParameterWriter(IReadOnlyDictionary<string, HostNumberArray> arrays, HostInteropTargetLayout layout)
    {
        _arrays = arrays ?? throw new ArgumentNullException(nameof(arrays));
        _layout = layout ?? throw new ArgumentNullException(nameof(layout));
    }

    public HostParameter? Write(string type, string argument, string variable)
    {
        if (!_arrays.TryGetValue(type, out var array)) return null;
        var stage = $"stageArray{_layout.ManagedReferenceSize * 8}";
        return new([variable, $"{variable}n"],
            $"[{variable}, {variable}n] = {stage}(host, {array.Convert.Name}({argument}, {array.Constructor}));", null,
            $"freeBlock(host, {variable});",
            [new("host-array-staging.mjs", stage), array.Convert, new("host-argument-lowering.mjs", "freeBlock")]);
    }
}
