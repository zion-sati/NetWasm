// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class AppendableStaticFieldClassifierTests
{
    private const string Source = """
        public class C
        {
            public static int Shared;
            public static readonly System.Collections.Generic.List<int> Names;
            public int Own;
            public static System.ReadOnlySpan<int> Data => [1, 2, 3, 4];
        }
        public class Generic<T> { public static int Each; }
        public class Set { public static int Started = 5; }
        """;

    [Theory]
    [InlineData("Shared", true)]
    [InlineData("Names", true)]
    [InlineData("Own", false)]
    [InlineData("Each", false)]
    [InlineData("Started", false)]
    public void AFieldThatNeedsOnlyStorageIs(string name, bool expected)
    {
        using var program = new LoadedFields(Source);

        Assert.Equal(expected, new AppendableStaticFieldClassifier().IsAppendable(program.Field(name), Program(), program.Services));
    }

    [Fact]
    public void AFieldWithTheAssemblysDataIsNot()
    {
        using var program = new LoadedFields(Source);
        var field = program.Field("Shared");

        Assert.False(new AppendableStaticFieldClassifier().IsAppendable(field with { InitialData = [1, 0, 0, 0] },
            Program(), program.Services));
    }

    // The program runs it before the first access already.
    [Fact]
    public void AFieldOfATypeWhoseStaticConstructorTheProgramHasIs()
    {
        using var program = new LoadedFields(Source);
        var constructor = program.StaticConstructor("Set");
        var running = Program(Method(1) with { Definition = constructor });

        Assert.True(new AppendableStaticFieldClassifier().IsAppendable(program.Field("Started"), running, program.Services));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        using var program = new LoadedFields(Source);
        var classifier = new AppendableStaticFieldClassifier();

        Assert.Throws<ArgumentNullException>("field", () => classifier.IsAppendable(null!, Program(), program.Services));
        Assert.Throws<ArgumentNullException>("program", () => classifier.IsAppendable(program.Field("Shared"), null!, program.Services));
        Assert.Throws<ArgumentNullException>("metadata", () => classifier.IsAppendable(program.Field("Shared"), Program(), null!));
    }
}
