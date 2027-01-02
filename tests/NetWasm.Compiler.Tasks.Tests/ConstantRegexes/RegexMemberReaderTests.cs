// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection;
using System.Reflection.Emit;
using System.Reflection.Metadata;
using System.Text.RegularExpressions;
using NetWasm.Compiler.Tasks.ConstantRegexes;

namespace NetWasm.Compiler.Tasks.Tests.ConstantRegexes;

public sealed class RegexMemberReaderTests
{
    private readonly RegexMemberReader _reader = new(new CSharpTypeNameProvider(), new RegexOverloadValidator());

    // Every public constructor and static method of Regex the SDK's .NET has.
    [Fact]
    public void FindsEveryMemberThatTakesAPatternAndNoOther()
    {
        var methods = typeof(Regex).GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(method => method.Name != "CompileToAssembly" && method.Name != "GetObjectData").ToArray();
        using var program = new EmittedMethod(il =>
        {
            foreach (var constructor in typeof(Regex).GetConstructors()) il.Emit(OpCodes.Newobj, constructor);
            foreach (var method in methods) il.Emit(OpCodes.Call, method);
            il.Emit(OpCodes.Call, typeof(string).GetMethod(nameof(string.Concat), [typeof(string), typeof(string)])!);
        });

        var found = _reader.Read(program.Metadata).Values.Select(member =>
            $"{member.ReturnType} {member.Name}({string.Join(", ", member.Parameters)})"
                .Replace("global::System.Text.RegularExpressions.", "").Replace("global::System.", "")).Order(StringComparer.Ordinal);

        Assert.Equal(
            [
                "Match Match(string, string)",
                "Match Match(string, string, RegexOptions)",
                "Match Match(string, string, RegexOptions, TimeSpan)",
                "MatchCollection Matches(string, string)",
                "MatchCollection Matches(string, string, RegexOptions)",
                "MatchCollection Matches(string, string, RegexOptions, TimeSpan)",
                "Regex.ValueMatchEnumerator EnumerateMatches(ReadOnlySpan<char>, string)",
                "Regex.ValueMatchEnumerator EnumerateMatches(ReadOnlySpan<char>, string, RegexOptions)",
                "Regex.ValueMatchEnumerator EnumerateMatches(ReadOnlySpan<char>, string, RegexOptions, TimeSpan)",
                "Regex.ValueSplitEnumerator EnumerateSplits(ReadOnlySpan<char>, string)",
                "Regex.ValueSplitEnumerator EnumerateSplits(ReadOnlySpan<char>, string, RegexOptions)",
                "Regex.ValueSplitEnumerator EnumerateSplits(ReadOnlySpan<char>, string, RegexOptions, TimeSpan)",
                "bool IsMatch(ReadOnlySpan<char>, string)",
                "bool IsMatch(ReadOnlySpan<char>, string, RegexOptions)",
                "bool IsMatch(ReadOnlySpan<char>, string, RegexOptions, TimeSpan)",
                "bool IsMatch(string, string)",
                "bool IsMatch(string, string, RegexOptions)",
                "bool IsMatch(string, string, RegexOptions, TimeSpan)",
                "int Count(ReadOnlySpan<char>, string)",
                "int Count(ReadOnlySpan<char>, string, RegexOptions)",
                "int Count(ReadOnlySpan<char>, string, RegexOptions, TimeSpan)",
                "int Count(string, string)",
                "int Count(string, string, RegexOptions)",
                "int Count(string, string, RegexOptions, TimeSpan)",
                "string Replace(string, string, MatchEvaluator)",
                "string Replace(string, string, MatchEvaluator, RegexOptions)",
                "string Replace(string, string, MatchEvaluator, RegexOptions, TimeSpan)",
                "string Replace(string, string, string)",
                "string Replace(string, string, string, RegexOptions)",
                "string Replace(string, string, string, RegexOptions, TimeSpan)",
                "string[] Split(string, string)",
                "string[] Split(string, string, RegexOptions)",
                "string[] Split(string, string, RegexOptions, TimeSpan)",
                "void .ctor(string)",
                "void .ctor(string, RegexOptions)",
                "void .ctor(string, RegexOptions, TimeSpan)",
            ],
            found);
    }

    [Fact]
    public void AProgramWithNoRegexHasNone()
    {
        using var program = new EmittedMethod(il => il.Emit(OpCodes.Call, typeof(string).GetMethod(nameof(string.IsNullOrEmpty))!));

        Assert.Empty(_reader.Read(program.Metadata));
    }

    // Members a later .NET, or another library's Regex, could have.
    [Fact]
    public void AnUnknownShapeOrTypeIsLeftAlone()
    {
        var regex = MetadataProgram.Regex("System.Text.RegularExpressions");
        Assert.Single(Read(regex.Method(".ctor", isInstance: true, "string")));
        Assert.Empty(Read(regex.Method(".ctor", isInstance: true)));
        Assert.Empty(Read(regex.Method(".ctor", isInstance: true, "int")));
        Assert.Empty(Read(regex.Method(".ctor", isInstance: true, "string", "int")));
        Assert.Empty(Read(regex.Method("IsMatch", isInstance: true, "string", "string")));
        Assert.Empty(Read(regex.Method("IsMatch", isInstance: false)));
        Assert.Empty(Read(regex.Method("IsMatch", isInstance: false, "int", "string")));
        Assert.Empty(Read(regex.Method("IsMatch", isInstance: false, "string")));
        Assert.Empty(Read(regex.Method("Replace", isInstance: false, "string", "string")));
        Assert.Empty(Read(regex.Method("Replace", isInstance: false, "string", "string", "int")));
        Assert.Empty(Read(regex.Method("Escape", isInstance: false, "string")));
        Assert.Empty(Read(regex.Field("IsMatch")));
        foreach (var scope in new[] { "netstandard", "System", "mscorlib" })
            Assert.Single(Read(MetadataProgram.Regex(scope).Method("IsMatch", isInstance: false, "string", "string")));
        Assert.Empty(Read(MetadataProgram.Regex("Other.Library").Method("IsMatch", isInstance: false, "string", "string")));
        Assert.Empty(Read(new MetadataProgram("System", "System", "Regex").Method("IsMatch", isInstance: false, "string", "string")));
        Assert.Empty(Read(new MetadataProgram("System", "System.Text.RegularExpressions", "Match").Method("IsMatch", false, "string", "string")));
        Assert.Empty(Read(new MetadataProgram(null, "System.Text.RegularExpressions", "Regex").Method("IsMatch", false, "string", "string")));
    }

    private IReadOnlyDictionary<int, RegexMember> Read(MetadataReaderProvider program)
    {
        using (program)
            return _reader.Read(program.GetMetadataReader());
    }

    [Fact]
    public void NullArgumentsAreRejected()
    {
        Assert.Throws<ArgumentNullException>(() => new RegexMemberReader(null!, new RegexOverloadValidator()));
        Assert.Throws<ArgumentNullException>(() => new RegexMemberReader(new CSharpTypeNameProvider(), null!));
        Assert.Throws<ArgumentNullException>(() => new RegexOverloadValidator().Accepts(null!));
        Assert.Throws<ArgumentNullException>(() => _reader.Read(null!));
    }
}
