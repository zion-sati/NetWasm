// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.KnownArguments;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.UnsafeAccessors;

namespace NetWasm.Compiler.Tests.Analysis.KnownArguments;

using static KnownArgumentTestKit;

public sealed class KnownArgumentCopyClassifierTests
{
    private static readonly MethodInstanceModel Tester = Method("Tester", 20, 1, returns: false);

    [Theory]
    [InlineData("KnownArguments")]
    [InlineData("NoBody")]
    [InlineData("RuntimeAsync")]
    [InlineData("RuntimeAsyncBody")]
    [InlineData("LoopTwin")]
    [InlineData("UnsafeAccessor")]
    [InlineData("Abstract")]
    [InlineData("Handled")]
    public void OnlyAMethodWithItsOwnDecodedBodyHasCopies(string fact)
    {
        var classifier = new KnownArgumentCopyClassifier(new CompilerHandledCallClassifier(new Intrinsics()));
        var definition = Tester.Definition;
        var method = fact switch
        {
            "KnownArguments" => Copy(Tester, new KnownArgument(0, KnownNull.Instance)),
            // A call the compiler replaces (here a JavaScript import) stays a call to the method.
            "Handled" => Tester with { Definition = definition with { JSImport = new("run", "tests") } },
            _ => Tester with
            {
                Definition = fact switch
                {
                    "NoBody" => definition with { RelativeVirtualAddress = 0 },
                    "RuntimeAsync" => definition with { IsRuntimeAsync = true },
                    "RuntimeAsyncBody" => definition with { RuntimeAsyncBodyOf = new EntityKey(Assembly, 0x06000099) },
                    "LoopTwin" => definition with { LoopTwinOf = new EntityKey(Assembly, 0x06000099) },
                    "UnsafeAccessor" => definition with { UnsafeAccessor = new UnsafeAccessorDeclaration(0, null, false, false) },
                    _ => definition with { IsAbstract = true },
                },
            },
        };

        Assert.True(classifier.Copies(Tester));
        Assert.False(classifier.Copies(method));
    }

    // An [Intrinsic] method the compiler does not handle runs its own IL, as string.Equals with a StringComparison does.
    [Fact]
    public void AnIntrinsicTheCompilerDoesNotHandleOrANoInliningMethodHasCopies()
    {
        var classifier = new KnownArgumentCopyClassifier(new CompilerHandledCallClassifier(new Intrinsics()));

        Assert.True(classifier.Copies(Tester with { Definition = Tester.Definition with { IsIntrinsic = true } }));
        Assert.True(classifier.Copies(Tester with { Definition = Tester.Definition with { IsNoInlining = true } }));
    }

    // A scan of the type table (Type.GetType by name reaches FindByName) runs its own IL; its copy keeps the definition
    // reachability reads the scan by.
    [Fact]
    public void AScanOfTheTypeTableHasCopies()
    {
        var classifier = new KnownArgumentCopyClassifier(new CompilerHandledCallClassifier(new Intrinsics()));
        var scan = Tester with
        {
            Definition = Tester.Definition with { Name = "FindByName" },
            DeclaringType = CliTypeIdentity.Named(new AssemblyIdentity("NetWasm.CoreLib"), "System", "Type", false),
        };

        Assert.True(ReachabilityMarkers.ScansTypeTable(scan));
        Assert.True(classifier.Copies(scan));
        Assert.True(ReachabilityMarkers.ScansTypeTable(Copy(scan, new KnownArgument(0, KnownNull.Instance))));
    }

    [Fact]
    public void RejectsMissingDependenciesAndInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new KnownArgumentCopyClassifier(null!));
        Assert.Throws<ArgumentNullException>(() =>
            new KnownArgumentCopyClassifier(new CompilerHandledCallClassifier(new Intrinsics())).Copies(null!));
    }
}
