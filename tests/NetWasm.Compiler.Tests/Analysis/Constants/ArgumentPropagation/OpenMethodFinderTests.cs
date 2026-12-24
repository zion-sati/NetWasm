// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants.ArgumentPropagation;

using static ConstantRewriteTestSupport;
using static PropagationFixtures;

public sealed class OpenMethodFinderTests
{
    [Fact]
    public void OpensWhatIsCalledOtherThanFromIlAndWhatASiteCannotFollow()
    {
        var bodies = Enumerable.Range(1, 12).Select(token => Echo(token)).ToArray();
        var methods = bodies.Select(static body => body.Method).ToArray();
        // A copy for known arguments of the rooted method 1: only its direct calls reach it.
        var copy = Echo(13);
        var copied = bodies[0].Method with { KnownArguments = KnownArgumentSet.Of([new KnownArgument(0, KnownNull.Instance)]) };
        copy = Built(copied, bodies[0].Body with { MethodInstance = copied });
        bodies = [.. bodies, copy];
        var objectMethod = methods[11] with { DeclaringType = CliTypeIdentity.Primitive("object", CliValueKind.ManagedReference, isValueType: false) };
        var wide = Static(20, CliValueKind.I4, CliValueKind.I4);
        DispatchCallSiteModel[] sites =
        [
            Site(1, methods[6], methods[6]) with { SharesObjectDispatch = true },
            Site(2, objectMethod, methods[7]),
            // Its target takes one parameter where the declaration takes two.
            Site(3, wide, methods[8], Static(21)),
            Site(4, methods[9], methods[9]),
        ];
        var places = Places([.. methods, copied with { Definition = copied.Definition with { Name = "copy" } }]);
        var program = new ReachableProgram(methods[3].Definition,
            ImmutableDictionary<EntityKey, ManagedMethodBody>.Empty.ToProgramDictionary(), [], [], [], [],
            [new ProgramExport("export", methods[2].Definition.Key)], [], ImmutableDictionary<EntityKey, MethodRootMap>.Empty,
            ImmutableDictionary<CliTypeIdentity, MethodInstanceModel>.Empty, [])
        {
            CallableMethods = ImmutableDictionary<string, MethodInstanceModel>.Empty.Add(methods[4].CanonicalName, methods[4]),
            NativeCallbacks = ImmutableDictionary<string, MethodInstanceModel>.Empty.Add(methods[5].CanonicalName, methods[5]),
            MethodDescriptors = ImmutableDictionary<string, MethodInstanceModel>.Empty.Add("descriptor", methods[10]),
            GeneratedCallees = ["a callee with no body"],
        };
        var roots = ReachabilityRoots.Empty with
        {
            Methods = [methods[0].Definition.Key],
            InvokedMethods = [methods[1].Definition.Key],
        };
        var inlined = new RecordingOpener();
        var finder = new OpenMethodFinder(inlined);

        var open = finder.Find(program, roots, bodies, sites, places);

        Assert.Equal([true, true, true, true, true, true, true, true, true, false, true, false, false], open);
        Assert.Equal(bodies, inlined.Seen);
        Assert.Throws<ArgumentNullException>(() => new OpenMethodFinder(null!));
    }

    private sealed class RecordingOpener : IInlinedMethodOpener
    {
        public List<ManagedMethodBody> Seen { get; } = [];
        public void Open(bool[] open, MethodPlaces places, ManagedMethodBody body) => Seen.Add(body);
    }
}
