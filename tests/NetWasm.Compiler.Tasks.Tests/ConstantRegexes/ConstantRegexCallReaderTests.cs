// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection;
using System.Reflection.Emit;
using System.Reflection.Metadata;
using System.Text.RegularExpressions;
using NetWasm.Compiler.Tasks.ConstantRegexes;

namespace NetWasm.Compiler.Tasks.Tests.ConstantRegexes;

public sealed class ConstantRegexCallReaderTests
{
    private static readonly RegexMemberReader Members = new(new CSharpTypeNameProvider(), new RegexOverloadValidator());

    private readonly IConstantRegexCallReader _reader = ConstantRegexFactory.Calls();

    // This assembly's own calls, below.
    [Fact]
    public void FindsTheCallsWhosePatternAndOptionsAreConstants()
    {
        var samples = typeof(Samples).GetMethods(BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.DeclaredOnly);
        var calls = _reader.Read(typeof(Samples).Assembly.Location);

        string Found(string name)
        {
            var token = samples.Single(method => method.Name == name).MetadataToken;
            return string.Join(";", calls.Where(call => call.Caller.MetadataToken == token).Select(call =>
                $"{call.Member.Name}/{call.Declaration.Pattern}/{call.Declaration.Options}/{call.Declaration.HasTimeout}"));
        }

        Assert.Equal(".ctor/a/CultureInvariant/False", Found(nameof(Samples.Pattern)));
        Assert.Equal(".ctor/b/IgnoreCase, CultureInvariant/False", Found(nameof(Samples.PatternAndOptions)));
        Assert.Equal(".ctor/c/CultureInvariant/True", Found(nameof(Samples.PatternAndTimeout)));
        Assert.Equal("Replace/d/Multiline, CultureInvariant/False", Found(nameof(Samples.StaticMethod)));
        Assert.Equal("", Found(nameof(Samples.UnknownPattern)));
        Assert.Equal("", Found(nameof(Samples.UnknownOptions)));
        Assert.DoesNotContain(calls, call => call.Declaration.Pattern == Derived.Pattern);
        Assert.All(calls, call => Assert.Equal(
            (typeof(Samples).Assembly.GetName().Name, typeof(Samples).Module.ModuleVersionId), (call.Caller.Assembly, call.Caller.ModuleVersion)));
    }

    [Fact]
    public void AnAssemblyThatNamesNoRegexMemberHasNoCallsRead()
    {
        var reader = new ConstantRegexCallReader(Members, new Unreadable(), new RegexDeclarationReader());

        Assert.Empty(reader.Read(typeof(object).Assembly.Location));
    }

    [Fact]
    public void ABodyThatIsNotCilHasNoCalls()
    {
        var reader = new ConstantRegexCallReader(Members, new Unreadable(), new RegexDeclarationReader());

        Assert.Empty(reader.Read(typeof(Samples).Assembly.Location));
    }

    [Fact]
    public void AModuleOrANativeLibraryHasNoCalls()
    {
        using var directory = new TemporaryFolder();
        Assert.Empty(_reader.Read(directory.Write("module.dll", ModuleImage.OfRegexConstructor())));
        Assert.Empty(_reader.Read(directory.Write("native.dll", ModuleImage.WithoutMetadata())));
    }

    [Fact]
    public void NullArgumentsAreRejected()
    {
        Assert.Throws<ArgumentNullException>(() => new ConstantRegexCallReader(null!, new Unreadable(), new RegexDeclarationReader()));
        Assert.Throws<ArgumentNullException>(() => new ConstantRegexCallReader(Members, null!, new RegexDeclarationReader()));
        Assert.Throws<ArgumentNullException>(() => new ConstantRegexCallReader(Members, new Unreadable(), null!));
        Assert.Throws<ArgumentException>(() => _reader.Read(" "));
    }

    private sealed class Unreadable : IConstantCallReader
    {
        public ImmutableArray<ConstantCall> Read(MetadataReader metadata, MethodBodyBlock body, IReadOnlySet<int> methods) =>
            throw new BadImageFormatException("not CIL");
    }

    private sealed class Derived() : Regex(Pattern)
    {
        public const string Pattern = "derived class's own";
    }

    // Read with the samples: a method without a body is passed over.
    private interface IBodiless
    {
        void Run();
    }

    private static class Samples
    {
        internal static Regex Pattern() => new("a");

        internal static Regex PatternAndOptions() => new("b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        internal static Regex PatternAndTimeout(TimeSpan timeout) => new("c", RegexOptions.None, timeout);

        internal static string StaticMethod(string text) => Regex.Replace(text, "d", "x", RegexOptions.Multiline);

        internal static Regex UnknownPattern(string pattern) => new(pattern, RegexOptions.None);

        internal static Regex UnknownOptions(RegexOptions options) => new("e", options);

        internal static Derived Subclass() => new Derived();
    }
}
