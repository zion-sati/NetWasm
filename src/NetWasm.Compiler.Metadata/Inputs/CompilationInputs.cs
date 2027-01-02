// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers.Binary;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs.Definitions;

namespace NetWasm.Compiler.Metadata.Inputs;

/// <summary>A 128-bit content fingerprint (XXH3-128); not a security boundary.</summary>
public readonly record struct InputFingerprint(ulong First, ulong Second);

/// <summary>
/// What an assembly's compile output is built from, in detail: its shape (every metadata
/// table but method bodies) and each method body by definition token. Two versions with
/// the same shape differ only in the bodies whose fingerprints differ.
/// </summary>
public sealed record AssemblyInputDetail(
    InputFingerprint Shape,
    FrozenDictionary<int, InputFingerprint> Bodies)
{
    // For an assembly a running program may be patched from, its definitions by what they are called, with those earlier
    // compiles of the program had; none for another.
    public FrozenDictionary<DefinitionIdentity, KeptDefinition> Definitions { get; init; } =
        FrozenDictionary<DefinitionIdentity, KeptDefinition>.Empty;

    // The shape without definitions, references and the mark of an assembly that has extension methods.
    public InputFingerprint ModuleShape { get; init; }

    // Whether the assembly has that mark, an attribute that comes with its first extension method.
    public bool HasExtensions { get; init; }
}

/// <summary>An input assembly: its bytes' fingerprint, and its detail once it has been read.</summary>
public sealed record AssemblyInputs(string Name, InputFingerprint Content, AssemblyInputDetail? Detail)
{
    // What its users depend on: its detail's shape, or, read without detail, all its content.
    public InputFingerprint Shape => Detail?.Shape ?? Content;
}

/// <summary>
/// What one analyzed method added to the whole program, and its definition. Where every virtual call is dispatched by
/// receiver flow, the fingerprint covers what the method gives the flow, and FlowSites lists its dispatched calls in
/// offset order, by which the early cutoff pairs an edited method's calls with the last compile's.
/// </summary>
public readonly record struct MethodContributionRecord(string Assembly, int Token, InputFingerprint Fingerprint)
{
    public ImmutableArray<FlowSiteRecord> FlowSites { get; init; } = [];
}

/// <summary>A dispatched call of a method: its IL offset and the method it declares it calls.</summary>
public readonly record struct FlowSiteRecord(int Offset, string Declaration);

/// <summary>The input assemblies of one compile, and what each analyzed method contributed.</summary>
public sealed record CompilationInputs(ImmutableArray<AssemblyInputs> Assemblies)
{
    public static CompilationInputs Empty { get; } = new([]);

    // By method canonical name; recorded after analysis.
    public FrozenDictionary<string, MethodContributionRecord> Contributions { get; init; } =
        FrozenDictionary<string, MethodContributionRecord>.Empty;

    // Everything any analyzed method adds to the program, one fingerprint an item; only a hot-reload build records it.
    public FrozenSet<InputFingerprint> Items { get; init; } = FrozenSet<InputFingerprint>.Empty;

    // Where calls of the program's methods can wait, by the method's canonical name, those an edit took away included: a
    // call of one may still wait. Only a method that can wait is here, and only of an assembly a program may be patched from.
    public FrozenDictionary<string, ImmutableArray<SuspensionPoint>> Suspensions { get; init; } =
        FrozenDictionary<string, ImmutableArray<SuspensionPoint>>.Empty;

    // What the program's types were that edits took away from the assemblies it may be patched from.
    public ImmutableArray<OlderImage> OlderImages { get; init; } = [];

    public AssemblyInputs? Find(string name)
    {
        foreach (var assembly in Assemblies)
        {
            if (string.Equals(assembly.Name, name, StringComparison.Ordinal)) return assembly;
        }
        return null;
    }
}

public enum AssemblyInputChange
{
    Unchanged,
    // Only method bodies changed; the changed bodies are listed.
    BodiesChanged,
    // Definitions were added, and perhaps bodies changed; both are listed. Every other definition kept its shape or is gone.
    Extended,
    // Types, members, signatures, references, attributes or data changed.
    ShapeChanged,
    // Changed without a recorded detail to compare with.
    Unknown,
    // The last compile's program had no such assembly.
    Joined,
}

public sealed record AssemblyInputDelta(string Name, AssemblyInputChange Change, ImmutableArray<int> ChangedBodies)
{
    // The added definitions' tokens.
    public ImmutableArray<int> Added { get; init; } = [];

    // The tokens of those an earlier compile had and the last one did not.
    public ImmutableArray<int> Returned { get; init; } = [];

    public ImmutableArray<RemovedDefinition> Removed { get; init; } = [];

    // The tokens of the definitions that were there and whose nullability annotations, or whose mark of extension methods, the C# compiler moved.
    public ImmutableArray<int> Reannotated { get; init; } = [];

    // Whether the mark of an assembly that has extension methods came or went.
    public bool IsExtensionMarkMoved { get; init; }
}

/// <summary>How a compile's inputs differ from the last compile's.</summary>
public sealed record CompilationInputChanges(ImmutableArray<AssemblyInputDelta> Assemblies, int Removed)
{
    // Whether every input is the same, or differs only in method bodies.
    public bool IsBodiesOnly => Removed == 0 && Assemblies.All(static assembly =>
        assembly.Change is AssemblyInputChange.Unchanged or AssemblyInputChange.BodiesChanged);
}

/// <summary>
/// The binary form of a compile's inputs, kept beside its compiled units. Bodies are written by token and contributions
/// by assembly, token and method name (ordinal), so two compiles of the same inputs write the same bytes.
/// </summary>
public static class CompilationInputsFormat
{
    private const uint Magic = 0x4E49574E; // "NWIN"
    private const int Version = 14;

    public static byte[] Write(CompilationInputs inputs)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true))
        {
            writer.Write(Magic);
            writer.Write(Version);
            writer.Write(inputs.Assemblies.Length);
            foreach (var assembly in inputs.Assemblies)
            {
                writer.Write(assembly.Name);
                Write(writer, assembly.Content);
                writer.Write(assembly.Detail is not null);
                if (assembly.Detail is not { } detail) continue;
                Write(writer, detail.Shape);
                writer.Write(detail.Bodies.Count);
                foreach (var (token, body) in detail.Bodies.OrderBy(static pair => pair.Key))
                {
                    writer.Write(token);
                    Write(writer, body);
                }
                Write(writer, detail.ModuleShape);
                writer.Write(detail.HasExtensions);
                writer.Write(detail.Definitions.Count);
                foreach (var (identity, definition) in detail.Definitions.OrderBy(static pair => pair.Value.Token))
                {
                    Write(writer, identity.Name);
                    writer.Write(identity.Alike);
                    writer.Write(definition.Token);
                    writer.Write(definition.Name);
                    Write(writer, definition.Shape);
                    Write(writer, definition.Annotations);
                    writer.Write(definition.IsBesideObject);
                    writer.Write(definition.IsVirtual);
                    writer.Write(definition.Owner);
                    writer.Write(definition.IsGone);
                }
            }
            writer.Write(inputs.Contributions.Count);
            // Numbers compare much faster than the names, which start alike. Only what one definition was made into has the same.
            var places = inputs.Contributions.Values.Select(static contribution => contribution.Assembly).Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal).Index().ToDictionary(static place => place.Item, static place => place.Index, StringComparer.Ordinal);
            foreach (var (name, contribution) in inputs.Contributions
                .OrderBy(pair => ((long)places[pair.Value.Assembly] << 32) | (uint)pair.Value.Token).ThenBy(static pair => pair.Key, StringComparer.Ordinal))
            {
                writer.Write(name);
                writer.Write(contribution.Assembly);
                writer.Write(contribution.Token);
                Write(writer, contribution.Fingerprint);
                var sites = contribution.FlowSites;
                writer.Write(sites.Length);
                foreach (var site in sites)
                {
                    writer.Write(site.Offset);
                    writer.Write(site.Declaration);
                }
            }
            writer.Write(inputs.Items.Count);
            foreach (var item in inputs.Items.Select(static item => new UInt128(item.First, item.Second)).Order())
                Write(writer, new((ulong)(item >> 64), (ulong)item));
            writer.Write(inputs.Suspensions.Count);
            foreach (var (name, points) in inputs.Suspensions.OrderBy(static pair => pair.Key, StringComparer.Ordinal))
            {
                writer.Write(name);
                writer.Write(points.Length);
                foreach (var point in points)
                {
                    writer.Write(point.State);
                    writer.Write(point.Place);
                    writer.Write(point.Kept);
                }
            }
            writer.Write(inputs.OlderImages.Length);
            foreach (var image in inputs.OlderImages)
            {
                writer.Write(image.Assembly);
                Write(writer, image.Content);
                writer.Write(image.Types.Length);
                foreach (var type in image.Types) writer.Write(type);
                writer.Write(image.Bytes.Length);
                writer.Write(image.Bytes.AsSpan());
            }
        }
        return stream.ToArray();
    }

    // The inputs written, or none for bytes of another format.
    public static CompilationInputs Read(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < 12 || BinaryPrimitives.ReadUInt32LittleEndian(bytes) != Magic ||
            BinaryPrimitives.ReadInt32LittleEndian(bytes[4..]) != Version)
        {
            return CompilationInputs.Empty;
        }
        try
        {
            using var stream = new MemoryStream(bytes.ToArray(), writable: false);
            using var reader = new BinaryReader(stream, Encoding.UTF8);
            reader.ReadUInt32();
            reader.ReadInt32();
            var count = reader.ReadInt32();
            if (count < 0) return CompilationInputs.Empty;
            var assemblies = ImmutableArray.CreateBuilder<AssemblyInputs>(count);
            for (var index = 0; index < count; index++)
            {
                var name = reader.ReadString();
                var content = ReadFingerprint(reader);
                AssemblyInputDetail? detail = null;
                if (reader.ReadBoolean())
                {
                    var shape = ReadFingerprint(reader);
                    var bodyCount = reader.ReadInt32();
                    if (bodyCount < 0) return CompilationInputs.Empty;
                    var bodies = new Dictionary<int, InputFingerprint>(bodyCount);
                    for (var body = 0; body < bodyCount; body++)
                    {
                        var token = reader.ReadInt32();
                        bodies[token] = ReadFingerprint(reader);
                    }
                    var moduleShape = ReadFingerprint(reader);
                    var hasExtensions = reader.ReadBoolean();
                    var definitionCount = reader.ReadInt32();
                    if (definitionCount < 0) return CompilationInputs.Empty;
                    var definitions = new Dictionary<DefinitionIdentity, KeptDefinition>();
                    for (var definition = 0; definition < definitionCount; definition++)
                    {
                        var identity = new DefinitionIdentity(ReadFingerprint(reader), reader.ReadInt32());
                        definitions[identity] = new(reader.ReadInt32(), reader.ReadString(), ReadFingerprint(reader))
                        {
                            Annotations = ReadFingerprint(reader),
                            IsBesideObject = reader.ReadBoolean(),
                            IsVirtual = reader.ReadBoolean(),
                            Owner = reader.ReadInt32(),
                            IsGone = reader.ReadBoolean(),
                        };
                    }
                    detail = new(shape, bodies.ToFrozenDictionary())
                    {
                        Definitions = definitions.ToFrozenDictionary(),
                        ModuleShape = moduleShape,
                        HasExtensions = hasExtensions,
                    };
                }
                assemblies.Add(new(name, content, detail));
            }
            var contributionCount = reader.ReadInt32();
            if (contributionCount < 0) return CompilationInputs.Empty;
            var contributions = new Dictionary<string, MethodContributionRecord>(contributionCount, StringComparer.Ordinal);
            for (var index = 0; index < contributionCount; index++)
            {
                var name = reader.ReadString();
                var contribution = new MethodContributionRecord(reader.ReadString(), reader.ReadInt32(), ReadFingerprint(reader));
                var siteCount = reader.ReadInt32();
                if (siteCount < 0) return CompilationInputs.Empty;
                var sites = ImmutableArray.CreateBuilder<FlowSiteRecord>(siteCount);
                for (var site = 0; site < siteCount; site++) sites.Add(new(reader.ReadInt32(), reader.ReadString()));
                contributions[name] = contribution with { FlowSites = sites.MoveToImmutable() };
            }
            var itemCount = reader.ReadInt32();
            if (itemCount < 0) return CompilationInputs.Empty;
            var items = new HashSet<InputFingerprint>();
            for (var index = 0; index < itemCount; index++) items.Add(ReadFingerprint(reader));
            var waiting = reader.ReadInt32();
            if (waiting < 0) return CompilationInputs.Empty;
            var suspensions = new Dictionary<string, ImmutableArray<SuspensionPoint>>(StringComparer.Ordinal);
            for (var index = 0; index < waiting; index++)
            {
                var name = reader.ReadString();
                var pointCount = reader.ReadInt32();
                if (pointCount < 0) return CompilationInputs.Empty;
                var points = ImmutableArray.CreateBuilder<SuspensionPoint>();
                for (var point = 0; point < pointCount; point++) points.Add(new(reader.ReadInt32(), reader.ReadString(), reader.ReadString()));
                suspensions[name] = points.ToImmutable();
            }
            var imageCount = reader.ReadInt32();
            if (imageCount < 0) return CompilationInputs.Empty;
            var images = ImmutableArray.CreateBuilder<OlderImage>();
            for (var index = 0; index < imageCount; index++)
            {
                var (name, content) = (reader.ReadString(), ReadFingerprint(reader));
                var typeCount = reader.ReadInt32();
                if (typeCount < 0) return CompilationInputs.Empty;
                var types = ImmutableArray.CreateBuilder<int>();
                for (var type = 0; type < typeCount; type++) types.Add(reader.ReadInt32());
                var length = reader.ReadInt32();
                if (length < 0 || length > stream.Length - stream.Position) return CompilationInputs.Empty;
                var image = reader.ReadBytes(length);
                // Another file would say something else of the types.
                if (ContentFingerprint.Of(image) != content) return CompilationInputs.Empty;
                images.Add(new(name, content, ImmutableCollectionsMarshal.AsImmutableArray(image), types.ToImmutable()));
            }
            return new(assemblies.MoveToImmutable())
            {
                Contributions = contributions.ToFrozenDictionary(StringComparer.Ordinal),
                Items = items.ToFrozenSet(),
                Suspensions = suspensions.ToFrozenDictionary(StringComparer.Ordinal),
                OlderImages = images.ToImmutable(),
            };
        }
        catch (EndOfStreamException)
        {
            return CompilationInputs.Empty;
        }
    }

    private static void Write(BinaryWriter writer, InputFingerprint fingerprint)
    {
        writer.Write(fingerprint.First);
        writer.Write(fingerprint.Second);
    }

    private static InputFingerprint ReadFingerprint(BinaryReader reader) => new(reader.ReadUInt64(), reader.ReadUInt64());
}
