// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

public sealed class AssignableTargetIndexTests
{
    private static readonly AssemblyIdentity Assembly = new("Tests");

    [Fact]
    public void RejectsMissingArguments()
    {
        Assert.Throws<ArgumentNullException>(() => new AssignableTargetIndex<string>(null!));
        var index = new AssignableTargetIndex<string>(new KeyTable([]));
        Assert.Throws<ArgumentNullException>(() => index.Add("target", null!));
        Assert.Throws<ArgumentNullException>(() => index.Targets(null!));
    }

    // A candidate visits the targets under each key it reaches that its arguments admit, those without an argument
    // key, and then the unbounded targets; an unbounded candidate visits every target in the order filed.
    [Fact]
    public void ACandidateVisitsOnlyTheTargetsItsKeysAndArgumentsAdmit()
    {
        var keys = new KeyTable([]);
        var index = new AssignableTargetIndex<string>(keys);
        File(index, keys, "OfDog", new("Contract", Set("Contract"), false) { ArgumentKey = "Dog" });
        File(index, keys, "OfCat", new("Contract", Set("Contract"), false) { ArgumentKey = "Cat" });
        File(index, keys, "OfOpen", new("Contract", Set("Contract"), false));
        File(index, keys, "Unbounded", new("open", Set(), true));
        File(index, keys, "OtherOfDog", new("Contract", Set("Contract"), false) { ArgumentKey = "Dog" });
        File(index, keys, "Other", new("Other", Set("Other"), false));

        Assert.Equal(["OfDog", "OfCat", "OfOpen", "Unbounded", "OtherOfDog", "Other"],
            Targets(index, keys, new("any", Set(), true)));
        Assert.Equal(["OfDog", "OtherOfDog", "OfOpen", "Unbounded"], Targets(index, keys,
            new("Dog", Set("Dog", "Contract", "Unfiled"), false) { Arguments = Arguments(("Contract", Set("Dog", "Bird"))) }));
        Assert.Equal(["OfDog", "OfCat", "OfOpen", "OtherOfDog", "Unbounded"], Targets(index, keys,
            new("Variant", Set("Contract"), false) { Arguments = Arguments(("Contract", null)) }));
        Assert.Equal(["OfDog", "OfCat", "OfOpen", "OtherOfDog", "Unbounded"], Targets(index, keys,
            new("Unnarrowed", Set("Contract"), false) { Arguments = Arguments(("Other", Set("Dog"))) }));
    }

    // An array's targets under the keys whose argument is its element are narrowed one level further: a target filed
    // by an argument whose own argument the element does not admit is not visited.
    [Fact]
    public void AnArraysElementNarrowsTheTargetsUnderItsElementKeys()
    {
        var keys = new KeyTable([]);
        var index = new AssignableTargetIndex<string>(keys);
        File(index, keys, "OfListOfDog", new("Sequence", Set("Sequence"), false)
        { ArgumentKey = "List", NestedArgumentKey = "Dog" });
        File(index, keys, "OfListOfCat", new("Sequence", Set("Sequence"), false)
        { ArgumentKey = "List", NestedArgumentKey = "Cat" });
        File(index, keys, "OfSetOfCat", new("Sequence", Set("Sequence"), false)
        { ArgumentKey = "Set", NestedArgumentKey = "Cat" });
        File(index, keys, "OfBagOfCat", new("Sequence", Set("Sequence"), false)
        { ArgumentKey = "Bag", NestedArgumentKey = "Cat" });
        File(index, keys, "OfList", new("Sequence", Set("Sequence"), false) { ArgumentKey = "List" });
        File(index, keys, "OfOpen", new("Sequence", Set("Sequence"), false));
        File(index, keys, "OtherOfListOfCat", new("Other", Set("Other"), false)
        { ArgumentKey = "List", NestedArgumentKey = "Cat" });

        var array = new TypeRelationshipKeys("array", Set("array", "Sequence", "Other"), false)
        {
            ElementKeys = Set("Sequence"),
            ElementArguments = Arguments(("List", Set("Dog")), ("Bag", null)),
        };

        Assert.Equal(["OfListOfDog", "OfSetOfCat", "OfBagOfCat", "OfList", "OfOpen", "OtherOfListOfCat"],
            Targets(index, keys, array));
    }

    private static void File(AssignableTargetIndex<string> index, KeyTable keys, string name, TypeRelationshipKeys typeKeys)
    {
        var type = Type(name);
        keys.Keys.Add(type, typeKeys);
        index.Add(name, type);
    }

    private static IEnumerable<string> Targets(
        AssignableTargetIndex<string> index, KeyTable keys, TypeRelationshipKeys candidateKeys)
    {
        var candidate = Type("Candidate" + keys.Keys.Count);
        keys.Keys.Add(candidate, candidateKeys);
        return [.. index.Targets(candidate)];
    }

    private static HashSet<string> Set(params string[] keys) => new(keys, StringComparer.Ordinal);

    private static Dictionary<string, IReadOnlySet<string>?> Arguments(
        params (string Key, IReadOnlySet<string>? Admitted)[] arguments) =>
        arguments.ToDictionary(static argument => argument.Key, static argument => argument.Admitted,
            StringComparer.Ordinal);

    private static CliTypeIdentity Type(string name) => CliTypeIdentity.Named(Assembly, "Tests", name, isValueType: false);

    private sealed class KeyTable(Dictionary<CliTypeIdentity, TypeRelationshipKeys> keys) : ITypeRelationshipKeyResolver
    {
        public Dictionary<CliTypeIdentity, TypeRelationshipKeys> Keys { get; } = keys;

        public TypeRelationshipKeys Resolve(CliTypeIdentity type) => Keys[type];
    }
}
