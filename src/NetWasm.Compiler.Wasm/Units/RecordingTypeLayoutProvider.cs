// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>Answers type layout queries and records each one as a unit dependency.</summary>
/// <remarks>
/// The layouts a compile gives types do not change, so each type's answer and its fingerprint are kept once asked: a
/// type test site asks for the layout of every type it matches, which looked up and fingerprinted each again for every
/// site. A provider serves one emission worker, so its answers are kept unlocked. Each answer is also kept boxed, as
/// the recorder takes it: boxing it again for every query allocated about 1.5 GB over the issue-253 SampleApp's
/// emission.
/// </remarks>
internal sealed class RecordingTypeLayoutProvider(
    ITypeLayoutProvider inner,
    IUnitDependencyRecorder recorder) : ITypeLayoutProvider
{
    private readonly ITypeLayoutProvider _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    private readonly IUnitDependencyRecorder _recorder = recorder ??
        throw new ArgumentNullException(nameof(recorder));
    private readonly Dictionary<CliTypeIdentity, (ObjectLayout Layout, object Recorded, UnitFingerprint Answer)> _layouts = [];
    private readonly Dictionary<CliTypeIdentity, (UnitLookup<ObjectLayout> Lookup, object Recorded, UnitFingerprint Answer)>
        _lookups = [];

    public int StringTypeId => Recorded(UnitQueryKind.StringTypeId, _inner.StringTypeId);

    public int TypeTypeId => Recorded(UnitQueryKind.TypeTypeId, _inner.TypeTypeId);

    public ObjectLayout GetObjectLayout(CliTypeIdentity type)
    {
        ArgumentNullException.ThrowIfNull(type);
        if (!_layouts.TryGetValue(type, out var known))
        {
            var layout = _inner.GetObjectLayout(type);
            var answer = new UnitFingerprintBuilder();
            answer.Add(layout);
            _layouts.Add(type, known = (layout, layout, answer.Finish()));
        }
        _recorder.Record(UnitQueryKind.ObjectLayout, type.CanonicalName, known.Answer, known.Recorded);
        return known.Layout;
    }

    public bool GetObjectLayout(CliTypeIdentity type, out ObjectLayout layout)
    {
        ArgumentNullException.ThrowIfNull(type);
        if (!_lookups.TryGetValue(type, out var known))
        {
            var found = _inner.GetObjectLayout(type, out var answered);
            var answer = new UnitFingerprintBuilder();
            answer.Add(found);
            if (found) answer.Add(answered);
            var lookup = new UnitLookup<ObjectLayout>(found, answered);
            _lookups.Add(type, known = (lookup, lookup, answer.Finish()));
        }
        _recorder.Record(UnitQueryKind.ObjectLayoutLookup, type.CanonicalName, known.Answer, known.Recorded);
        layout = known.Lookup.Value;
        return known.Lookup.Found;
    }

    public ObjectLayout GetObjectLayout(EntityKey type)
    {
        var layout = _inner.GetObjectLayout(type);
        var answer = new UnitFingerprintBuilder();
        answer.Add(layout);
        _recorder.Record(UnitQueryKind.ObjectLayoutOfDefinition, UnitQueryKeys.Of(type), answer.Finish(), layout);
        return layout;
    }

    private int Recorded(UnitQueryKind kind, int value)
    {
        var answer = new UnitFingerprintBuilder();
        answer.Add(value);
        _recorder.Record(kind, string.Empty, answer.Finish(), value);
        return value;
    }
}

/// <summary>Stable text keys for recorded query arguments.</summary>
internal static class UnitQueryKeys
{
    // A definition's metadata token shifts when its assembly gains a member; the key then
    // names another definition, whose answer differs, so the unit is not reused.
    public static string Of(EntityKey key) => $"{key.Assembly.Name}:0x{key.MetadataToken:x8}";
}
