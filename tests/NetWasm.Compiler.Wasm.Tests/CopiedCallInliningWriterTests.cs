// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Inlining;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Encoding;
using NetWasm.Compiler.Wasm.ModuleEncoding;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class CopiedCallInliningWriterTests
{
    private const int Imports = 3;
    private const int Bound = BinaryenInliningLimits.OneCallerMaxFunctionSize;
    private static readonly AssemblyIdentity Assembly = new("Twins");

    [Fact]
    public void RejectsMissingCollaborators()
    {
        var scanner = new WasmIndexOperandScanner();
        var counter = new WasmInstructionCounter();
        Assert.Throws<ArgumentNullException>("inner", () => new CopiedCallInliningWriter(null!, scanner, counter));
        Assert.Throws<ArgumentNullException>("scanner", () => new CopiedCallInliningWriter(new RecordingWriter(), null!, counter));
        Assert.Throws<ArgumentNullException>("counter", () => new CopiedCallInliningWriter(new RecordingWriter(), scanner, null!));
        var writer = new CopiedCallInliningWriter(new RecordingWriter(), scanner, counter);
        var output = new WasmBinaryWriter(new WasmBinaryBuffer());
        Assert.Throws<ArgumentNullException>("output", () => writer.Write(null!, [], 0));
        Assert.Throws<ArgumentNullException>("functions", () => writer.Write(output, null!, 0));
        Assert.Throws<ArgumentOutOfRangeException>("functionImportCount", () => writer.Write(output, [], -1));
    }

    [Fact]
    public void AFunctionCalledOnceByAMethodAndOnceByItsTwinIsHintedToInline()
    {
        // 0 is method 1 and calls its twin 1; both call 2 once.
        var functions = Functions(
            Method(1, Body(10, calls: [2, 1])),
            Twin(1, Body(10, calls: [2])),
            Method(2, Body(100)));

        var written = Write(functions);

        Assert.Equal([false, false, true], written.Select(function => function.IsAggressiveInlining));
        Assert.True(written[1].IsNoInlining);
    }

    [Fact]
    public void FunctionsWithNothingToHintAreWrittenAsTheyAre()
    {
        var functions = Functions(Method(1, Body(10, calls: [1])), Method(2, Body(10)));
        var inner = new RecordingWriter();

        new CopiedCallInliningWriter(inner, new WasmIndexOperandScanner(), new WasmInstructionCounter())
            .Write(new WasmBinaryWriter(new WasmBinaryBuffer()), functions, Imports);

        Assert.Same(functions, inner.Functions);
    }

    [Fact]
    public void CallsFromTwoMethodsOrTwiceFromOneAreNotHinted()
    {
        // 2 is called by methods 0 and 3; 4 is called twice by 0 and once by its twin 1; 5 is called twice by 3, which
        // has no twin; 8 is called by 0, by its twin and by the twin 7 of method 6; 13 is called by 11 and its twin 12,
        // and first by the twin 10 of method 9.
        var functions = Functions(
            Method(1, Body(10, calls: [2, 1, 4, 4, 8])),
            Twin(1, Body(10, calls: [2, 4, 8])),
            Method(2, Body(10)),
            Method(3, Body(10, calls: [2, 5, 5])),
            Method(4, Body(10)),
            Method(5, Body(10)),
            Method(6, Body(10, calls: [7])),
            Twin(6, Body(10, calls: [8])),
            Method(8, Body(10)),
            Method(9, Body(10, calls: [10])),
            Twin(9, Body(10, calls: [13])),
            Method(10, Body(10, calls: [13, 12])),
            Twin(10, Body(10, calls: [13])),
            Method(11, Body(10)));

        Assert.Empty(Hint(functions));
    }

    [Fact]
    public void ATwinCountsAsItsCallerOnlyWhereItsOneCallerCompilesTheMethodItCopies()
    {
        // 1 is method 2's twin but called by method 1's function 0; 4 is method 3's twin, called by both of method 3's
        // instantiations 2 and 3, which share its key; 8 is method 7's twin, called by 7, which compiles no method. Each
        // twin is then a caller of its own.
        var functions = Functions(
            Method(1, Body(10, calls: [5, 1])),
            Twin(2, Body(10, calls: [5])),
            Method(3, Body(10, calls: [6, 4])),
            Method(3, Body(10, calls: [4])),
            Twin(3, Body(10, calls: [6])),
            Method(5, Body(10)),
            Method(6, Body(10)),
            Function(Body(10, calls: [9, 8])),
            Twin(7, Body(10, calls: [9])),
            Method(8, Body(10)));

        Assert.Empty(Hint(functions));
    }

    [Fact]
    public void TwoInstantiationsOfOneMethodAreTwoCallers()
    {
        // Functions 0 and 2 are two instantiations of method 1, which share its key; 1 is 0's twin. 3 is called by 2 and
        // by 0's twin; 4 by 0, its twin and 2.
        var functions = Functions(
            Method(1, Body(10, calls: [1, 4])),
            Twin(1, Body(10, calls: [3, 4, 3])),
            Method(1, Body(10, calls: [3, 4])),
            Method(2, Body(10)),
            Method(3, Body(10)));

        Assert.Empty(Hint(functions));
    }

    [Fact]
    public void ARecursiveMethodIsNotHintedIntoItself()
    {
        // Method 1 calls itself once and its twin calls it: its one call outside twins is its own.
        var functions = Functions(
            Method(1, Body(10, calls: [0, 1])),
            Twin(1, Body(10, calls: [0])));

        Assert.Empty(Hint(functions));
    }

    [Fact]
    public void FunctionsTakenAsValuesOrWithHintsOfTheirOwnAreNotHinted()
    {
        // 0 and its twin 1 call 2 (a ref.func of it in 5), 3 (never inline) and 4 (already inline); 6 calls 8 once and
        // its twin 7 takes 8 as a value, which is not a call.
        var functions = Functions(
            Method(1, Body(10, calls: [1, 2, 3, 4])),
            Twin(1, Body(10, calls: [2, 3, 4])),
            Method(2, Body(10)),
            Method(3, Body(10)) with { IsNoInlining = true },
            Method(4, Body(10)) with { IsAggressiveInlining = true },
            Method(5, Body(10, references: [2])),
            Method(6, Body(10, calls: [7, 8])),
            Twin(6, Body(10, references: [8])),
            Method(8, Body(10)));

        Assert.Empty(Hint(functions));
    }

    [Fact]
    public void CallsOfImportsAndOtherIndicesAreNotCalls()
    {
        // 0 calls an import, an index past the definitions and its twin; global.get 2 reads a global.
        var functions = Functions(
            Method(1, Body(10, calls: [-1, 9, 1, 2], globals: [2])),
            Twin(1, Body(10, calls: [2])),
            Method(2, Body(10)));

        Assert.Equal([2], Hint(functions).Order());
    }

    [Fact]
    public void AFunctionIsHintedOnlyWithinTheOneCallerLimit()
    {
        var functions = Functions(
            Method(1, Body(10, calls: [1, 2, 3])),
            Twin(1, Body(10, calls: [2, 3])),
            Method(2, Body(Bound)),
            Method(3, Body(Bound + 1)));

        Assert.Equal([2], Hint(functions).Order());
    }

    [Fact]
    public void TheLimitCountsWhatBinaryenInlinesIntoTheFunctionFirstOnceForEachCall()
    {
        // Each of 2 to 6 is called once by 0 and once by its twin 1. 2 absorbs its single-caller 7 (and so is past the
        // limit before its call of 10); 3 calls 8, which
        // is past the limit and stays a call; 4 calls the already hinted 9 twice; 5 calls 10, which has two callers, and
        // 11, a value; 6 calls never-inline 12.
        var functions = Functions(
            Method(1, Body(10, calls: [1, 2, 3, 4, 5, 6])),
            Twin(1, Body(10, calls: [2, 3, 4, 5, 6])),
            Method(2, Body(600, calls: [7, 10])),
            Method(3, Body(600, calls: [8])),
            Method(4, Body(400, calls: [9, 9])),
            Method(5, Body(600, calls: [10, 11, 10])),
            Method(6, Body(600, calls: [12])),
            Method(7, Body(401)),
            Method(8, Body(Bound + 1)),
            Method(9, Body(301)) with { IsAggressiveInlining = true },
            Method(10, Body(500)),
            Method(11, Body(500)),
            Method(12, Body(500)) with { IsNoInlining = true },
            Method(13, Body(10, references: [11])));

        Assert.Equal([3, 5, 6], Hint(functions).Order());
    }

    [Fact]
    public void AHintedFunctionCountsInItsCallersSize()
    {
        // Method 1 (0, twin 1) calls method 2 (2, twin 3), which calls 4 and 7 once, as does its twin: 4 is hinted, 7 is
        // past the limit and stays a call, and 2, with 4 and the already hinted 5, is past the limit. 5 calls its
        // single-caller 6, which calls 5 back: the cycle counts each once.
        var functions = Functions(
            Method(1, Body(10, calls: [1, 2])),
            Twin(1, Body(10, calls: [2])),
            Method(2, Body(400, calls: [3, 7, 4, 5])),
            Twin(2, Body(400, calls: [4, 7])),
            Method(4, Body(600)),
            Method(5, Body(10, calls: [6])) with { IsAggressiveInlining = true },
            Method(6, Body(10, calls: [5])),
            Method(7, Body(Bound + 1)));

        Assert.Equal([4], Hint(functions).Order());
    }

    [Fact]
    public void ATwinCalledTwiceByItsMethodStillCountsAsItsMethod()
    {
        // Method 1 runs its twin from two failed tests; 2 is called once by each.
        var functions = Functions(
            Method(1, Body(10, calls: [1, 2, 1])),
            Twin(1, Body(10, calls: [2])),
            Method(2, Body(10)));

        Assert.Equal([2], Hint(functions).Order());
    }

    [Fact]
    public void CopiesOfOneCallInAVersionedMethodAndItsTwinAreHinted()
        // Method 1 (0) runs its loop's copy and the loop as written, each calling 2 at the call its IL makes at site 7,
        // and its twin 1 calls 2 there too: three calls, one call of the program as read.
        => Assert.Equal([2], Hint(Functions(
            Method(1, Body(10, calls: [1, 2, 2])) with { CallSites = [0, 7, 7] },
            Twin(1, Body(10, calls: [2])) with { CallSites = [7] },
            Method(2, Body(100)))).Order());

    [Fact]
    public void CopiesOfOneCallInOneFunctionAreHinted()
        // 1 is called twice by 0 at site 5, as an unrolled loop's copies call it.
        => Assert.Equal([1], Hint(Functions(
            Method(1, Body(10, calls: [1, 1])) with { CallSites = [5, 5] },
            Method(2, Body(100)))).Order());

    [Fact]
    public void ACopyWhoseSiteWasLostFallsBackToTheTwinRule()
    {
        // Method 1 (0) calls 2 at site 7 and again from a copy that lost the site, and its twin 1 calls 2 at site 7: the
        // calls are not known to be copies, and 0 calls 2 twice outside its twin, so 2 is not hinted. Method 4 (3) calls
        // 5 once, and its twin 4 once, neither naming a site: the twin rule hints 5 as before.
        var functions = Functions(
            Method(1, Body(10, calls: [1, 2, 2])) with { CallSites = [0, 7, 0] },
            Twin(1, Body(10, calls: [2])) with { CallSites = [7] },
            Method(2, Body(100)),
            Method(4, Body(10, calls: [4, 5])) with { CallSites = [0, 0] },
            Twin(4, Body(10, calls: [5])) with { CallSites = [0] },
            Method(5, Body(100)));

        Assert.Equal([5], Hint(functions).Order());
    }

    [Fact]
    public void CallsAtTwoSitesOrAtNoneAreNotCopies()
    {
        // 0 calls 1 at sites 5 and 6, 2 at 5 and at none, and 3 at none twice; 4 calls 5 twice at site 5 but names the
        // sites of no call.
        var functions = Functions(
            Method(1, Body(10, calls: [1, 1, 2, 2, 3, 3])) with { CallSites = [5, 6, 5, 0, 0, 0] },
            Method(2, Body(10)),
            Method(3, Body(10)),
            Method(4, Body(10)),
            Method(5, Body(10, calls: [5, 5])),
            Method(6, Body(10)));

        Assert.Empty(Hint(functions));
    }

    [Fact]
    public void CopiesOfOneCallAreHintedOnlyFromOneFunctionCalledMoreThanOnce()
    {
        // 0 and 1, two methods, call 2 at site 5; 3 calls 4 once at site 5, which Binaryen inlines unhinted; 5 calls
        // itself twice at site 5.
        var functions = Functions(
            Method(1, Body(10, calls: [2])) with { CallSites = [5] },
            Method(2, Body(10, calls: [2])) with { CallSites = [5] },
            Method(3, Body(10)),
            Method(4, Body(10, calls: [4])) with { CallSites = [5] },
            Method(5, Body(10)),
            Method(6, Body(10, calls: [5, 5])) with { CallSites = [5, 5] });

        Assert.Empty(Hint(functions));
    }

    [Fact]
    public void AFunctionNamingTheSitesOfOtherCallsThanItMakesIsRejected()
    {
        // 0 makes two calls (an import's and 1's) besides taking 1 as a value, and names the sites of three.
        var functions = Functions(
            Method(1, Body(10, calls: [-1, 1], references: [1])) with { CallSites = [0, 5, 5] },
            Method(2, Body(10)));

        var error = Assert.Throws<InvalidOperationException>(() => Hint(functions));
        Assert.Contains("makes 2 calls but names the sites of 3", error.Message, StringComparison.Ordinal);
    }

    private static List<WasmFunctionDefinition> Functions(params WasmFunctionDefinition[] functions) => [.. functions];

    private static WasmFunctionDefinition Function(byte[] body) =>
        new($"f{body.Length}", WasmFunctionType.Create(CliValueKind.Void), body);

    private static WasmFunctionDefinition Method(int row, byte[] body) =>
        Function(body) with { Method = new EntityKey(Assembly, 0x06000000 | row) };

    // A loop twin, which the compiler never inlines.
    private static WasmFunctionDefinition Twin(int row, byte[] body) =>
        Function(body) with { Method = new EntityKey(Assembly, 0x16000000 | row), IsNoInlining = true };

    private static IReadOnlyList<WasmFunctionDefinition> Write(IReadOnlyList<WasmFunctionDefinition> functions)
    {
        var inner = new RecordingWriter();
        new CopiedCallInliningWriter(inner, new WasmIndexOperandScanner(), new WasmInstructionCounter())
            .Write(new WasmBinaryWriter(new WasmBinaryBuffer()), functions, Imports);
        return inner.Functions!;
    }

    private static HashSet<int> Hint(IReadOnlyList<WasmFunctionDefinition> functions) =>
        new CopiedCallInliningWriter(new RecordingWriter(), new WasmIndexOperandScanner(), new WasmInstructionCounter())
            .Hint(functions, Imports);

    // No locals; a call to each defined function in calls (-1 an import), a ref.func and drop of each in references, a
    // global.get and drop of each in globals, nops to the instruction count, end.
    private static byte[] Body(int instructions, int[]? calls = null, int[]? references = null, int[]? globals = null)
    {
        var body = new List<byte> { 0x00 };
        var count = 0;
        foreach (var callee in calls ?? [])
        {
            body.Add(0x10);
            body.AddRange(Leb(callee < 0 ? 0 : Imports + callee));
            count++;
        }
        foreach (var callee in references ?? [])
        {
            body.Add(0xD2);
            body.AddRange(Leb(Imports + callee));
            body.Add(0x1A);
            count += 2;
        }
        foreach (var global in globals ?? [])
        {
            body.Add(0x23);
            body.AddRange(Leb(global));
            body.Add(0x1A);
            count += 2;
        }
        for (; count < instructions; count++) body.Add(0x01);
        body.Add(0x0B);
        return [.. body];
    }

    private static IEnumerable<byte> Leb(int value)
    {
        do
        {
            var next = (byte)(value & 0x7F);
            value >>= 7;
            yield return value == 0 ? next : (byte)(next | 0x80);
        }
        while (value != 0);
    }

    private sealed class RecordingWriter : IFunctionInlineAnnotationWriter
    {
        public IReadOnlyList<WasmFunctionDefinition>? Functions { get; private set; }

        public void Write(IWasmBinaryWriter output, IReadOnlyList<WasmFunctionDefinition> functions, int functionImportCount) =>
            Functions = functions;
    }
}
