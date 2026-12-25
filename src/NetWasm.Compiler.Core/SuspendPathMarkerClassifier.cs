// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Core;

public sealed class SuspendPathMarkerClassifier(ITypeRepository types) : ISuspendPathMarkerClassifier
{
    private const string MarkerType = "System.Runtime.CompilerServices.RuntimeAsync";
    private const string MarkerName = "SuspendPath";

    private readonly ITypeRepository _types = types ?? throw new ArgumentNullException(nameof(types));

    public bool IsMarker(MethodDefinitionModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        return method.Name == MarkerName &&
            method.IsStatic &&
            method.Signature.ParameterTypes.IsEmpty &&
            _types.GetTypeDefinition(method.DeclaringType).FullName == MarkerType;
    }
}
