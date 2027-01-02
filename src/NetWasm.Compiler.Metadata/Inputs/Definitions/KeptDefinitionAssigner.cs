// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.Inputs.Definitions;

/// <summary>
/// Knows an edited assembly's definitions as the last compile did: one that compile had keeps its token and name, and a new
/// one gets a token past every one ever given, so a removed one's is never another's.
/// </summary>
internal sealed class KeptDefinitionAssigner : IDefinitionAssigner
{
    private readonly CompilationInputs _last;
    private readonly IOrdinalOwnerFinderFactory _owners;
    private readonly IImageDefinitionReader _definitions;
    private readonly IDefinitionRenamer _renamer;
    private readonly IBesideObjectFieldClassifier _besideObjects;

    public KeptDefinitionAssigner(CompilationInputs last, IOrdinalOwnerFinderFactory owners, IImageDefinitionReader definitions,
        IDefinitionRenamer renamer, IBesideObjectFieldClassifier besideObjects)
    {
        _last = last ?? throw new ArgumentNullException(nameof(last));
        _owners = owners ?? throw new ArgumentNullException(nameof(owners));
        _definitions = definitions ?? throw new ArgumentNullException(nameof(definitions));
        _renamer = renamer ?? throw new ArgumentNullException(nameof(renamer));
        _besideObjects = besideObjects ?? throw new ArgumentNullException(nameof(besideObjects));
    }

    public AssignedDefinitions Assign(AssemblyIdentity assembly, PEReader image, MetadataReader reader)
    {
        if (_last.Find(assembly.Name)?.Detail is not { Definitions.Count: > 0 } last) return AssignedDefinitions.Image;
        var owners = _owners.Create(image, reader);
        var definitions = _definitions.Read(reader, owners);
        var ends = last.Definitions.Values.GroupBy(static kept => Table(kept.Token)).ToDictionary(static table => table.Key,
            static table => table.Max(static kept => kept.Token));
        var tokens = new Dictionary<int, int>();
        var names = new Dictionary<int, string>();
        var beside = new HashSet<int>();
        var found = 0;
        foreach (var (imageToken, definition) in definitions.OrderBy(static definition => definition.Key))
        {
            if (last.Definitions.TryGetValue(definition.Identity, out var kept))
            {
                found++;
                tokens.Add(imageToken, kept.Token);
                if (kept.GeneratedName is { } name) names.Add(imageToken, name);
                if (kept.IsBesideObject) beside.Add(kept.Token);
                continue;
            }
            var table = Table(imageToken);
            var token = ends[table] = ends.GetValueOrDefault(table, (int)table << 24) + 1;
            tokens.Add(imageToken, token);
            if (table == TableIndex.Field && MetadataTokens.FieldDefinitionHandle(imageToken & 0xFFFFFF) is var field &&
                last.Definitions.ContainsKey(definitions[MetadataTokens.GetToken(reader.GetFieldDefinition(field).GetDeclaringType())].Identity) &&
                _besideObjects.Classify(reader, field))
            {
                beside.Add(token);
            }
        }
        var known = new DefinitionTokens(tokens);
        var renamed = _renamer.Rename(reader, names, known);
        // Where nothing moved or went, the image's own tokens and names say the same, and a full compile can use them too.
        return found == last.Definitions.Count && beside.Count == 0 && renamed.AreImages && tokens.All(static token => token.Key == token.Value)
            ? AssignedDefinitions.Image
            : new(known, renamed) { FieldsBesideObjects = beside.ToFrozenSet() };
    }

    private static TableIndex Table(int token) => (TableIndex)(token >> 24);
}
