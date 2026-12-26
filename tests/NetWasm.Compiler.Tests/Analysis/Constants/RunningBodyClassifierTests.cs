// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.UnsafeAccessors;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

// A method's IL body runs when it is called unless something else answers the call: no body, the JIT or this compiler
// (an intrinsic), the runtime-async lowering, a feature switch, a JSImport, an UnsafeAccessor or a whole-program fact,
// or its call marks an await's suspension.
public sealed class RunningBodyClassifierTests
{
    private static readonly AssemblyIdentity Assembly = new("fixture");
    private static readonly MethodDefinitionModel Plain =
        new(new(Assembly, 0x06000001), new(Assembly, 0x02000001), "M", true, MethodSignatureModel.Create(CliValueKind.I4), 1);
    private static readonly EntityKey Other = new(Assembly, 0x06000002);

    [Fact]
    public void PlainBodyRuns() => Assert.True(Classifier().Runs(Plain));

    [Theory]
    [InlineData("no body")]
    [InlineData("intrinsic attribute")]
    [InlineData("runtime async")]
    [InlineData("runtime async body")]
    [InlineData("runtime async body of")]
    [InlineData("runtime async resumer")]
    [InlineData("feature switch")]
    [InlineData("JSImport")]
    [InlineData("UnsafeAccessor")]
    public void MethodAnsweredElsewhereDoesNotRun(string shape)
    {
        var method = shape switch
        {
            "no body" => new MethodDefinitionModel(Plain.Key, Plain.DeclaringType, "M", true, Plain.Signature, 0),
            "intrinsic attribute" => Plain with { IsIntrinsic = true },
            "runtime async" => Plain with { IsRuntimeAsync = true },
            "runtime async body" => Plain with { RuntimeAsyncBody = Other },
            "runtime async body of" => Plain with { RuntimeAsyncBodyOf = Other },
            "runtime async resumer" => Plain with { RuntimeAsyncResumer = Other },
            "feature switch" => Plain with { FeatureSwitch = "Switch" },
            "JSImport" => Plain with { JSImport = new InteropImportDeclaration("answer", "Lib.m") },
            _ => Plain with { UnsafeAccessor = new UnsafeAccessorDeclaration(1, "Target", true, false) },
        };

        Assert.False(Classifier().Runs(method));
    }

    [Fact]
    public void RegisteredIntrinsicDoesNotRun() => Assert.False(Classifier(intrinsic: Plain.Key).Runs(Plain));

    [Fact]
    public void ProgramFactQueryDoesNotRun() => Assert.False(Classifier(query: Plain.Key).Runs(Plain));

    [Fact]
    public void SuspensionMarkerDoesNotRun() => Assert.False(Classifier(marker: Plain.Key).Runs(Plain));

    [Fact]
    public void NullArgumentsThrow()
    {
        Assert.Throws<ArgumentNullException>(() => new RunningBodyClassifier(null!, new Queries(null), new Markers(null)));
        Assert.Throws<ArgumentNullException>(() => new RunningBodyClassifier(new Registry(null), null!, new Markers(null)));
        Assert.Throws<ArgumentNullException>(() => new RunningBodyClassifier(new Registry(null), new Queries(null), null!));
        Assert.Throws<ArgumentNullException>(() => Classifier().Runs(null!));
    }

    private static RunningBodyClassifier Classifier(EntityKey? intrinsic = null, EntityKey? query = null, EntityKey? marker = null) =>
        new(new Registry(intrinsic), new Queries(query), new Markers(marker));

    private sealed class Queries(EntityKey? query) : IProgramFactQueries
    {
        public bool IsQuery(MethodDefinitionModel method) => method.Key == query;
    }

    private sealed class Registry(EntityKey? intrinsic) : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic value)
        {
            value = default;
            return method == intrinsic;
        }
    }
}
