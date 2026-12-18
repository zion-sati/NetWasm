// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Runtime.CompilerServices;

namespace NetWasm.Compiler.Tests;

public sealed partial class CompilerArchitectureTests
{
    // Coverlet skips an iterator's state dispatch only when the iterator's own type carries CompilerGenerated, which the
    // iterator type of a local function lacks: it nests in its closure's class (Roslyn's <>c__DisplayClass or <>c), which
    // carries the attribute instead.
    // The coverage gate would count that dispatch as a branch no test takes, so a compiler iterator is a method of a
    // class (a private state class when it needs the caller's locals).
    [Fact]
    public void IteratorsAreNotLocalFunctionsOfAClosure()
    {
        var iterators = GetProductionTypes()
            .Where(type => typeof(System.Collections.IEnumerator).IsAssignableFrom(type) &&
                type.DeclaringType is { } closure && closure.Name.StartsWith("<>c", StringComparison.Ordinal) &&
                closure.IsDefined(typeof(CompilerGeneratedAttribute), false) &&
                !type.IsDefined(typeof(CompilerGeneratedAttribute), false))
            .Select(type => type.FullName)
            .ToArray();

        Assert.True(iterators.Length == 0, string.Join(Environment.NewLine, iterators));
    }
}
