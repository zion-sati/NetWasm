// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Globalization;

namespace NetWasm.Wit.Bindings;

internal sealed record WitRecordMemberNames(
    ImmutableArray<string> Fields);

internal sealed record WitVariantMemberNames(
    string TagProperty,
    ImmutableArray<string> CaseTags,
    ImmutableArray<string> Factories,
    ImmutableArray<string?> PayloadProperties);

internal static class WitGeneratedMemberNames
{
    private sealed record Candidate(string Key, string Natural, string Suffix);

    public static WitRecordMemberNames ForRecord(
        string typeName,
        IReadOnlyList<string> fieldNames,
        Func<string, string> format)
    {
        var candidates = fieldNames
            .Select((name, index) => new Candidate(
                index.ToString(CultureInfo.InvariantCulture),
                format(name),
                "Field"))
            .ToArray();

        var allocated = Allocate(candidates, [typeName]);

        return new(
            [.. Enumerable.Range(0, fieldNames.Count)
                .Select(index => allocated[index.ToString(CultureInfo.InvariantCulture)])]);
    }

    public static WitVariantMemberNames ForVariant(
        string typeName,
        IReadOnlyList<(string Name, bool HasPayload)> cases,
        Func<string, string> format)
    {
        var tagProperty = "Tag";
        while (tagProperty == typeName)
        {
            tagProperty += "_";
        }

        var candidates = new List<Candidate>();

        for (var index = 0; index < cases.Count; index++)
        {
            if (cases[index].HasPayload)
            {
                candidates.Add(new(
                    $"payload:{index}",
                    format(cases[index].Name) + "Value",
                    "Value"));
            }
        }

        for (var index = 0; index < cases.Count; index++)
        {
            candidates.Add(new(
                $"factory:{index}",
                format(cases[index].Name),
                "Case"));
        }

        var allocated = Allocate(candidates, [typeName, tagProperty]);

        var caseTagCandidates = cases
            .Select((item, index) => new Candidate(
                index.ToString(CultureInfo.InvariantCulture),
                format(item.Name),
                "Case"))
            .ToArray();
        var caseTags = Allocate(caseTagCandidates, [$"{typeName}Tag"]);

        return new(
            tagProperty,
            [.. Enumerable.Range(0, cases.Count)
                .Select(index => caseTags[index.ToString(CultureInfo.InvariantCulture)])],
            [.. Enumerable.Range(0, cases.Count)
                .Select(index => allocated[$"factory:{index}"])],
            [.. Enumerable.Range(0, cases.Count)
                .Select(index => cases[index].HasPayload
                    ? allocated[$"payload:{index}"]
                    : null)]);
    }

    private static Dictionary<string, string> Allocate(
        IReadOnlyList<Candidate> candidates,
        IEnumerable<string> fixedNames)
    {
        var used = new HashSet<string>(fixedNames, StringComparer.Ordinal);
        var names = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var candidate in candidates)
        {
            if (used.Add(candidate.Natural))
            {
                names.Add(candidate.Key, candidate.Natural);
            }
        }

        foreach (var candidate in candidates)
        {
            if (names.ContainsKey(candidate.Key))
            {
                continue;
            }

            var name = candidate.Natural + candidate.Suffix;
            while (!used.Add(name))
            {
                name += "_";
            }

            names.Add(candidate.Key, name);
        }

        return names;
    }
}

