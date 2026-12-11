// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.UnsafeAccessors;

namespace NetWasm.Compiler.Analysis;

internal interface IUnsafeAccessorFieldExposure
{
    // Whether an UnsafeAccessor in the program returns a reference to the field, so code that cannot name the field
    // can still write it.
    bool Exposes(FieldInstanceModel field);
}

// Strategy: the compile's accessor declarations, found once, each asked about the field.
internal sealed class UnsafeAccessorFieldExposure(
    IEnumerable<MethodDefinitionModel> methods,
    IUnsafeAccessorFieldExposureClassifier exposures) : IUnsafeAccessorFieldExposure
{
    private readonly IUnsafeAccessorFieldExposureClassifier _exposures =
        exposures ?? throw new ArgumentNullException(nameof(exposures));
    private readonly Lazy<MethodDefinitionModel[]> _accessors = new(() =>
        [.. (methods ?? throw new ArgumentNullException(nameof(methods))).Where(static method => method.UnsafeAccessor is not null)]);

    public bool Exposes(FieldInstanceModel field)
    {
        ArgumentNullException.ThrowIfNull(field);
        return _accessors.Value.Any(accessor => _exposures.Classify(accessor, field));
    }
}
