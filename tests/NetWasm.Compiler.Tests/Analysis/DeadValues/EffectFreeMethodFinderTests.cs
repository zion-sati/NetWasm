// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.DeadValues;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.DeadValues;

using static EffectFreeTestSupport;

// The least set of methods each of whose needs is in it: a method that needs nothing, then those needing only those.
// A method in a cycle of calls never joins, nor one that needs a method outside the bodies or one that is no candidate.
public sealed class EffectFreeMethodFinderTests
{
    [Fact]
    public void MethodsNeedingOnlyEffectFreeMethodsJoin()
    {
        // 1 needs nothing, 2 needs 1, 3 needs 1 and 2: given callers first, so the order of the bodies does not decide.
        Assert.Equal("1 2 3", Find(new() { [3] = [1, 2], [2] = [1], [1] = [] }));
    }

    [Theory]
    [InlineData("recursion")]
    [InlineData("mutual recursion")]
    [InlineData("callee outside the bodies")]
    [InlineData("callee that is no candidate")]
    public void MethodsThatMayNeverReturnOrMayActStayOut(string shape)
    {
        Dictionary<int, int[]?> needs = shape switch
        {
            "recursion" => new() { [1] = [1], [2] = [] },
            "mutual recursion" => new() { [1] = [3], [3] = [1], [2] = [] },
            "callee outside the bodies" => new() { [1] = [9], [2] = [] },
            _ => new() { [1] = [3], [3] = null, [2] = [] },
        };

        Assert.Equal("2", Find(needs));
    }

    [Fact]
    public void CallersOfAMethodThatStaysOutStayOut() =>
        Assert.Equal("", Find(new() { [1] = [2], [2] = [3], [3] = [3] }));

    [Fact]
    public void NoBodiesFindNothing() => Assert.Equal("", Find([]));

    [Fact]
    public void NullArgumentsThrow()
    {
        Assert.Throws<ArgumentNullException>(() => new EffectFreeMethodFinder(null!));
        Assert.Throws<ArgumentNullException>(() => new EffectFreeMethodFinder(new Reader([])).Find(null!));
    }

    private static string Find(Dictionary<int, int[]?> needs)
    {
        var bodies = needs.Keys.Select(token => Body(Method(token), [Int(0), Op(CilOperation.Return)])).ToArray();
        var free = new EffectFreeMethodFinder(new Reader(needs)).Find(bodies);
        return string.Join(" ", needs.Keys.Where(token => free.Contains(Method(token).CanonicalName)).Order());
    }

    // Each body needs the methods its token's entry names, or is no candidate when the entry is null.
    private sealed class Reader(Dictionary<int, int[]?> needs) : IEffectFreeBodyReader
    {
        public ImmutableHashSet<string>? Read(ManagedMethodBody method) =>
            needs[method.Method.Definition.Key.MetadataToken - 0x06000000] is { } needed
                ? [.. needed.Select(token => Method(token).CanonicalName)]
                : null;
    }
}
