// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.ComponentModel;

public interface IWasmCoreModuleValidator
{
    // Function references are allowed only in a module whose similar functions were merged, and relaxed SIMD only in
    // one compiled with it.
    void Validate(string path, ComponentTarget target, bool functionReferences = false, bool relaxedSimd = false);
}

public sealed class WasmCoreModuleValidator(
    IComponentPackageOperationRunner operations) : IWasmCoreModuleValidator
{
    private readonly IComponentPackageOperationRunner _operations = operations ??
        throw new ArgumentNullException(nameof(operations));

    private const string SupportedFeatures =
        "mvp,mutable-global,saturating-float-to-int,sign-extension,reference-types," +
        "multi-value,bulk-memory,exceptions,multi-memory,simd";

    public void Validate(string path, ComponentTarget target, bool functionReferences = false, bool relaxedSimd = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(target);
        if (target.Width is not ("wasm32" or "wasm64"))
        {
            throw new ArgumentOutOfRangeException(nameof(target));
        }
        var features = target.Width == "wasm64"
            ? SupportedFeatures + ",memory64"
            : SupportedFeatures;
        if (functionReferences)
        {
            features += ",function-references";
        }
        if (relaxedSimd)
        {
            features += ",relaxed-simd";
        }
        _operations.Run(["validate", path, "--features", features],
            "validate the linked core module");
    }
}
