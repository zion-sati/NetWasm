// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Kickoffs;

// Roslyn marks a method it compiled to a state machine with an attribute whose argument is the machine,
// [AsyncStateMachine(typeof(<M>d__n))] or, for an async iterator, [AsyncIteratorStateMachine], the machine nested in the
// method's own type. One pass over the custom attributes; a declaring type's nested types are indexed by name once, when the
// first of its methods names a machine.
internal sealed class StateMachineKickoffFinder : IStateMachineKickoffFinder
{
    private const string Namespace = "System.Runtime.CompilerServices";

    private readonly string _attributeName;

    public StateMachineKickoffFinder(string attributeName)
    {
        _attributeName = attributeName ?? throw new ArgumentNullException(nameof(attributeName));
    }

    public Dictionary<MethodDefinitionHandle, AsyncStateMachineKickoff> Find(MetadataReader reader)
    {
        ArgumentNullException.ThrowIfNull(reader);
        var kickoffs = new Dictionary<MethodDefinitionHandle, AsyncStateMachineKickoff>();
        Dictionary<TypeDefinitionHandle, Dictionary<string, TypeDefinitionHandle>>? nested = null;
        foreach (var handle in reader.CustomAttributes)
        {
            var attribute = reader.GetCustomAttribute(handle);
            if (attribute.Parent.Kind != HandleKind.MethodDefinition ||
                !IsStateMachineAttribute(reader, attribute.Constructor) ||
                MachineName(reader, attribute) is not { } name)
            {
                continue;
            }
            var method = (MethodDefinitionHandle)attribute.Parent;
            var declaring = reader.GetMethodDefinition(method).GetDeclaringType();
            nested ??= [];
            if (!nested.TryGetValue(declaring, out var byName))
            {
                byName = [];
                foreach (var type in reader.GetTypeDefinition(declaring).GetNestedTypes())
                    byName.TryAdd(reader.GetString(reader.GetTypeDefinition(type).Name), type);
                nested[declaring] = byName;
            }
            if (!byName.TryGetValue(name, out var machine)) continue;
            foreach (var candidate in reader.GetTypeDefinition(machine).GetMethods())
            {
                if (!reader.StringComparer.Equals(reader.GetMethodDefinition(candidate).Name, "MoveNext")) continue;
                kickoffs[method] = new(machine, candidate);
                break;
            }
        }
        return kickoffs;
    }

    private bool IsStateMachineAttribute(MetadataReader reader, EntityHandle constructor)
    {
        // A custom attribute's constructor is a MemberRef or a MethodDef (ECMA-335 II.22.10).
        var owner = constructor.Kind == HandleKind.MemberReference
            ? reader.GetMemberReference((MemberReferenceHandle)constructor).Parent
            : (EntityHandle)reader.GetMethodDefinition((MethodDefinitionHandle)constructor).GetDeclaringType();
        return owner.Kind switch
        {
            HandleKind.TypeReference when reader.GetTypeReference((TypeReferenceHandle)owner) is var type =>
                reader.StringComparer.Equals(type.Namespace, Namespace) && reader.StringComparer.Equals(type.Name, _attributeName),
            HandleKind.TypeDefinition when reader.GetTypeDefinition((TypeDefinitionHandle)owner) is var type =>
                reader.StringComparer.Equals(type.Namespace, Namespace) && reader.StringComparer.Equals(type.Name, _attributeName),
            _ => false,
        };
    }

    // The machine's own name: the attribute's one argument is the machine's serialized type name ("N.C+<M>d__3",
    // "N.C`1+<M>d__3`1"), its last nested segment the machine's name. Roslyn's names escape nothing.
    private static string? MachineName(MetadataReader reader, CustomAttribute attribute)
    {
        var blob = reader.GetBlobReader(attribute.Value);
        if (blob.Length < 3 || blob.ReadUInt16() != 1 || blob.ReadSerializedString() is not { } serialized) return null;
        var end = serialized.IndexOf(',');
        if (end >= 0) serialized = serialized[..end];
        if (serialized.Contains('\\')) return null;
        var separator = serialized.LastIndexOf('+');
        return separator < 0 ? null : serialized[(separator + 1)..];
    }
}
