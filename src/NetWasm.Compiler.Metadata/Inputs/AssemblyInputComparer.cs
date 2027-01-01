// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.Metadata.Inputs;

public sealed class AssemblyInputComparer : IAssemblyInputComparer
{
    public AssemblyInputDelta Compare(AssemblyInputs? previous, AssemblyInputs current)
    {
        ArgumentNullException.ThrowIfNull(current);
        if (previous is null) return new(current.Name, AssemblyInputChange.Joined, []);
        if (previous.Content == current.Content) return new(current.Name, AssemblyInputChange.Unchanged, []);
        if (previous.Detail is not { } old || current.Detail is not { } now) return new(current.Name, AssemblyInputChange.Unknown, []);
        if (old.Shape == now.Shape && old.Bodies.Keys.ToHashSet().SetEquals(now.Bodies.Keys))
            return new(current.Name, AssemblyInputChange.BodiesChanged, ChangedBodies(old, now, []));
        if (!Extends(old, now)) return new(current.Name, AssemblyInputChange.ShapeChanged, []);
        ImmutableArray<int> added = [.. now.Definitions.Where(definition => !old.Definitions.ContainsKey(definition.Key))
            .Select(static definition => definition.Value.Token).Order()];
        return new(current.Name, added.IsEmpty ? AssemblyInputChange.BodiesChanged : AssemblyInputChange.Extended, ChangedBodies(old, now, added))
        {
            Added = added,
            Returned = [.. now.Definitions.Where(definition => !definition.Value.IsGone && old.Definitions.TryGetValue(definition.Key, out var before) && before.IsGone)
                .Select(static definition => definition.Value.Token).Order()],
            Removed = Removed(old, now),
            IsExtensionMarkMoved = old.HasExtensions != now.HasExtensions,
            Reannotated = [.. now.Definitions.Where(definition => old.Definitions.TryGetValue(definition.Key, out var before) && before.Annotations != definition.Value.Annotations)
                .Select(static definition => definition.Value.Token).Order()],
        };
    }

    // Whether every definition both have, of an assembly whose definitions are kept, has the shape it had.
    private static bool Extends(AssemblyInputDetail old, AssemblyInputDetail now) =>
        old.Definitions.Count != 0 && old.ModuleShape == now.ModuleShape &&
        now.Definitions.All(definition => !old.Definitions.TryGetValue(definition.Key, out var before) ||
            before == definition.Value with { Annotations = before.Annotations, IsGone = before.IsGone });

    // One that went with its class is removed once more when the class comes back without it, for the class's objects had it.
    private static ImmutableArray<RemovedDefinition> Removed(AssemblyInputDetail old, AssemblyInputDetail now)
    {
        var gone = old.Definitions.Values.Where(static definition => definition.IsGone).Select(static definition => definition.Token).ToHashSet();
        var back = now.Definitions.Values.Where(definition => !definition.IsGone && gone.Contains(definition.Token)).Select(static definition => definition.Token).ToHashSet();
        var removed = now.Definitions.Where(definition => definition.Value.IsGone && old.Definitions.TryGetValue(definition.Key, out var before) && (!before.IsGone || back.Contains(definition.Value.Owner)))
            .Select(static definition => definition.Value).OrderBy(static definition => definition.Token).ToArray();
        if (removed.Length == 0) return [];
        var names = now.Definitions.Values.ToDictionary(static definition => definition.Token, static definition => definition.Name);
        return [.. removed.Select(definition => new RemovedDefinition(definition.Token, definition.Name, definition.Owner, names[definition.Owner]) { IsVirtual = definition.IsVirtual })];
    }

    private static ImmutableArray<int> ChangedBodies(AssemblyInputDetail old, AssemblyInputDetail now, ImmutableArray<int> added) =>
        [.. now.Bodies.Where(body => !(old.Bodies.TryGetValue(body.Key, out var before) && before == body.Value) && added.BinarySearch(body.Key) < 0)
            .Select(static body => body.Key).Order()];
}
