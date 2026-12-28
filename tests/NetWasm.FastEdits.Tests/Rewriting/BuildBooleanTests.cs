// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.Build.Evaluation;
using NetWasm.FastEdits.Rewriting;
using NetWasm.FastEdits.Tests.Projects;

namespace NetWasm.FastEdits.Tests.Rewriting;

public sealed class BuildBooleanTests
{
    static BuildBooleanTests() => MSBuildFolder.Use();

    [Theory]
    [InlineData("true", true)]
    [InlineData("True", true)]
    [InlineData("on", true)]
    [InlineData("Yes", true)]
    [InlineData("!false", true)]
    [InlineData("!off", true)]
    [InlineData("!NO", true)]
    [InlineData("false", false)]
    [InlineData("Off", false)]
    [InlineData("no", false)]
    [InlineData("!true", false)]
    [InlineData("!on", false)]
    [InlineData("!yes", false)]
    public void ReadsWhatMSBuildReads(string value, bool expected)
    {
        Assert.Equal(expected, BuildBoolean.Parse(value));
        // MSBuild compares two booleans by what they mean.
        using var collection = new ProjectCollection(new Dictionary<string, string> { ["Value"] = value });
        var project = new Project(System.Xml.XmlReader.Create(new StringReader("""<Project><PropertyGroup><Is Condition="'$(Value)' == 'true'">yes</Is></PropertyGroup></Project>""")), null, null, collection);
        Assert.Equal(expected, project.GetPropertyValue("Is") == "yes");
    }

    [Theory]
    [InlineData("1")]
    [InlineData(" true")]
    public void AnythingElseEndsFastEdits(string value) =>
        Assert.Contains(value, Assert.Throws<NoFastEditsException>(() => BuildBoolean.Parse(value)).Message, StringComparison.Ordinal);
}
