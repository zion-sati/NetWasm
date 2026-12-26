// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.ModuleEmission;

internal sealed class KeptLayoutReader : IKeptLayoutReader
{
    public UnitKeptLayouts Read(ManagedLayoutSnapshot layouts)
    {
        ArgumentNullException.ThrowIfNull(layouts);
        var (types, data) = (layouts.TypeLayouts, layouts.StaticData);
        var answers = new Dictionary<(UnitQueryKind Kind, string Key), ReadOnlyMemory<byte>>();
        void Keep<T>(UnitQueryKind kind, IEnumerable<(string Key, T Answer)> laidOut)
        {
            // A layout's encoding ends in no list others share, so its head is the whole of it.
            foreach (var (key, answer) in laidOut) answers.TryAdd((kind, key), UnitAnswerCodec.Encode(kind, key, answer)!.Value.Head);
        }

        Keep(UnitQueryKind.ObjectLayout, types.ConstructedObjects.Concat(types.ObjectIdentities).Select(static type => (type.Key.CanonicalName, type.Value)));
        Keep(UnitQueryKind.ObjectLayoutOfDefinition, types.Objects.Select(static type => (UnitQueryKeys.Of(type.Key), type.Value)));
        Keep(UnitQueryKind.ValueLayout, types.ValueLayoutState.Values.Select(static type => (type.Key.CanonicalName, type.Value)));
        Keep(UnitQueryKind.InstanceField, types.ValueLayoutState.ConstructedFields.Select(static field => (field.Key, field.Value)));
        Keep(UnitQueryKind.InstanceFieldOfDefinition, types.ValueLayoutState.Fields.Select(static field => (UnitQueryKeys.Of(field.Key), field.Value)));
        Keep(UnitQueryKind.StaticField, data.ConstructedStaticFields.Select(static field => (field.Key, field.Value)));
        Keep(UnitQueryKind.StaticFieldOfDefinition, data.StaticFields.Select(static field => (UnitQueryKeys.Of(field.Key), field.Value)));
        Keep(UnitQueryKind.StringLayout, data.Strings.Select(static text => (text.Key, text.Value)));
        return new(answers);
    }
}
