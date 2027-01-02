// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;
using NetWasm.FastEdits.Compilation;

namespace NetWasm.FastEdits.Tests.Compilation;

public sealed class AnalyzerConfigurationTests
{
    private static readonly AnalyzerConfigSet Configuration = AnalyzerConfigSet.Create((AnalyzerConfig[])
    [
        AnalyzerConfig.Parse("is_global = true\nbuild_property.RootNamespace = App\ndotnet_diagnostic.CS0169.severity = error", "/p/.globalconfig"),
        AnalyzerConfig.Parse("[a.cs]\nindent = 3\ngenerated_code = true\ndotnet_diagnostic.CS0168.severity = none\n[b.cs]\ngenerated_code = false\n[c.cs]\ngenerated_code = maybe", "/p/.editorconfig"),
    ], out _);

    private static SyntaxTree Tree(string path) => CSharpSyntaxTree.ParseText("", path: path);

    [Fact]
    public void GivesTheValuesOfAFileAndTheGlobalOnes()
    {
        var values = new AnalyzerConfigValuesProvider(Configuration);

        Assert.True(values.GlobalOptions.TryGetValue("build_property.RootNamespace", out var name));
        Assert.Equal("App", name);
        Assert.True(values.GetOptions(Tree("/p/a.cs")).TryGetValue("indent", out var indent));
        Assert.Equal("3", indent);
        Assert.Contains("indent", values.GetOptions(Tree("/p/a.cs")).Keys);
        Assert.False(values.GetOptions(Tree("/p/b.cs")).TryGetValue("indent", out _));
    }

    // Another object is a change for a generator.
    [Fact]
    public void APathAlwaysGetsTheSameObject()
    {
        var values = new AnalyzerConfigValuesProvider(Configuration);

        Assert.Same(values.GetOptions(Tree("/p/a.cs")), values.GetOptions(Tree("/p/a.cs")));
        Assert.Same(values.GetOptions(Tree("/p/a.cs")), values.GetOptions(new AdditionalFile("/p/a.cs", SourceText.From(""))));
    }

    [Theory]
    [InlineData("/p/a.cs", GeneratedKind.MarkedGenerated)]
    [InlineData("/p/b.cs", GeneratedKind.NotGenerated)]
    [InlineData("/p/c.cs", GeneratedKind.Unknown)]
    [InlineData("/p/d.cs", GeneratedKind.Unknown)]
    public void KnowsWhatIsMarkedAsGenerated(string path, GeneratedKind expected) =>
        Assert.Equal(expected, new SeverityProvider(Configuration).IsGenerated(Tree(path), TestContext.Current.CancellationToken));

    [Fact]
    public void GivesTheSeveritiesOfAFileAndTheGlobalOnes()
    {
        var severities = new SeverityProvider(Configuration);

        Assert.True(severities.TryGetDiagnosticValue(Tree("/p/a.cs"), "CS0168", TestContext.Current.CancellationToken, out var severity));
        Assert.Equal(ReportDiagnostic.Suppress, severity);
        Assert.False(severities.TryGetDiagnosticValue(Tree("/p/b.cs"), "CS0168", TestContext.Current.CancellationToken, out _));
        Assert.True(severities.TryGetGlobalDiagnosticValue("CS0169", TestContext.Current.CancellationToken, out severity));
        Assert.Equal(ReportDiagnostic.Error, severity);
        Assert.False(severities.TryGetGlobalDiagnosticValue("CS0168", TestContext.Current.CancellationToken, out _));
    }

    [Fact]
    public void ValuesAndFilesHaveAContent()
    {
        Assert.Throws<ArgumentNullException>("values", static () => new AnalyzerConfigValues(null!));
        Assert.Throws<ArgumentNullException>("path", static () => new AdditionalFile(null!, SourceText.From("")));
        Assert.Throws<ArgumentNullException>("text", static () => new AdditionalFile("/p/a.txt", null!));
    }
}
