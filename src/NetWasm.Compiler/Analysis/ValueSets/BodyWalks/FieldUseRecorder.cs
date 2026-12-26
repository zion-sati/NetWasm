// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

// A static field's use may run its class's constructor, whatever its type.
internal sealed class FieldUseRecorder(IFollowedTypeReader types) : IFieldUseRecorder
{
    private readonly IFollowedTypeReader _types = types ?? throw new ArgumentNullException(nameof(types));

    public bool Record(ValueWalk walk, ValueField field)
    {
        ArgumentNullException.ThrowIfNull(walk);
        ArgumentNullException.ThrowIfNull(field);
        if (field.Definition.IsStatic) walk.Parts.StaticTypes.Add(field.DeclaringType);
        if (_types.Read(field.Definition.SignatureType) == FollowedType.No) return false;
        walk.Parts.Fields.Add(field);
        return true;
    }
}
