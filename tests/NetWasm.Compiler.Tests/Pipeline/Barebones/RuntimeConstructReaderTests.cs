// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.NativeInterop;
using NetWasm.Compiler.Pipeline.Barebones;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;

namespace NetWasm.Compiler.Tests.Pipeline.Barebones;

public sealed class RuntimeConstructReaderTests
{
    // What the fake resolves an instruction's call to.
    private MethodInstanceModel? _called;
    private CompilerOptions _options = Options;

    [Theory]
    [InlineData(CilOperation.Call)]
    [InlineData(CilOperation.CallVirtual)]
    [InlineData(CilOperation.LoadFunction)]
    public void APlainDllImportNeedsALibraryToLink(CilOperation operation)
    {
        _called = Method(new NativeImportDeclaration("sqlite3", "open", default, false, false, null));

        Assert.Equal([new(0x20, "a call of Called, which [DllImport] takes from the native library 'sqlite3', " +
            "and the program links no library of that name: add its archive as a NativeLibrary item, " +
            "or add [WasmImportLinkage] to import the function from the module 'sqlite3'")], Read(Instruction(operation)));
        _options = Options with { NativeArchives = [("sqlite3", "sqlite.a")] };
        Assert.Empty(Read(Instruction(operation)));
    }

    [Fact]
    public void AnImportFromAModuleIsAllowed()
    {
        _called = Method(new NativeImportDeclaration("env", "now", default, false, false, null) { HasWasmImportLinkage = true });

        Assert.Empty(Read(Instruction(CilOperation.Call)));
    }

    [Fact]
    public void AHostsImportNeedsAHost()
    {
        const string Expected = "a call of Called, which a NetWasm host answers: import it with [DllImport] and [WasmImportLinkage]";

        _called = Called with { Definition = Called.Definition with { JSImport = new("now", "env") } };
        Assert.Equal([new(0x20, Expected)], Read(Instruction(CilOperation.Call)));

        _called = Called with { Definition = Called.Definition with { WitImport = new("test:app/clock", "now") } };
        Assert.Equal([new(0x20, Expected)], Read(Instruction(CilOperation.Call)));
    }

    // The module's own table holds the methods that are called through pointers.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void FunctionPointersNeedNothing(bool unmanaged)
    {
        _called = unmanaged ? Called with { Definition = Called.Definition with { NativeCallback = new([], null, false, false) } } : Called;

        Assert.Empty(Read(Instruction(CilOperation.LoadFunction)));
        Assert.Empty(Read(Instruction(CilOperation.CallIndirect, new CilOperand.CallSite(MethodSignatureModel.Create(CliValueKind.Void), unmanaged))));
    }

    [Fact]
    public void ATypeofNeedsATypeObject() =>
        Assert.Equal([new(0x20, "typeof, which needs a Type object")], Read(Instruction(CilOperation.MaterializeType)));

    [Theory]
    [InlineData("NetWasm.Unsupported", "Text", "text made at run time: write it into an arena, arena.String($\"...\"), or into the program's own memory")]
    [InlineData("NetWasm.Unsupported", "ValueText", "the text of a type that has none here: write an enum as a number, (int)value, and the other types part by part")]
    [InlineData("NetWasm.Unsupported", "Digits", "rounding to a number of digits: multiply by a power of ten, round, and divide")]
    [InlineData("NetWasm.Unsupported", "Comparer", "a comparer object: call EqualityComparer<T>.Default.Equals(x, y) and GetHashCode(x) on it with plain values")]
    [InlineData("NetWasm.Unsupported", "BuilderText", "ToString() on a StringBuilder: write arena.String($\"{builder}\"), or copy its characters into a span")]
    [InlineData("NetWasm.Unsupported", "Enumerator", "a loop over IEnumerable<T>, which needs an object: loop over the collection itself, or over a span")]
    [InlineData("NetWasm.Unsupported", "OrderComparer", "a comparer object: call Comparer<T>.Default.Compare(x, y) with two plain values")]
    [InlineData("NetWasm.Unsupported", "Order", "the order of a type that has none: implement IComparable<T>, or give the call a comparer")]
    [InlineData("System.Span`1", "ToString", "the text of a span, which makes a string: write new string(span)")]
    [InlineData("System.ReadOnlySpan`1", "ToArray", "ToArray(), which makes an array: create it with new, and copy the span into it")]
    [InlineData("System.Span`1", "Slice", null)]
    [InlineData("NetWasm.Unsupported", "Other", null)]
    [InlineData("App.Unsupported", "Text", null)]
    public void TheLibraryNamesWhatItDoesNotHave(string type, string member, string? description) =>
        Assert.Equal(description, UnsupportedLibraryMembers.Describe(type, member));

    [Fact]
    public void OtherInstructionsNeedNothing()
    {
        Assert.Empty(Read(Instruction(CilOperation.Nop)));
        Assert.Empty(Read(Instruction(CilOperation.Call)));
    }

    [Fact]
    public void MissingInputsAreRefused()
    {
        Assert.Throws<ArgumentNullException>("calledMethods", () => new RuntimeConstructReader(null!));
        var reader = new RuntimeConstructReader(Calls());
        Assert.Throws<ArgumentNullException>("body", () => reader.Read(null!, BarebonesFixtures.Program(), Options).ToArray());
        Assert.Throws<ArgumentNullException>("program", () => reader.Read(Body(), null!, Options).ToArray());
        Assert.Throws<ArgumentNullException>("options", () => reader.Read(Body(), BarebonesFixtures.Program(), null!).ToArray());
    }

    private static CompilerOptions Options => EmissionFixtures.Options;

    private static MethodInstanceModel Called { get; } = BarebonesFixtures.Method(1, "Called");

    private static MethodInstanceModel Method(NativeImportDeclaration import) =>
        Called with { Definition = Called.Definition with { NativeImport = import } };

    private BarebonesConstruct[] Read(CilInstruction instruction) =>
        [.. new RuntimeConstructReader(Calls()).Read(Body(instruction), BarebonesFixtures.Program(), _options)];

    private ICalledMethodResolverFactory Calls() => EmissionFixtures.Fake<ICalledMethodResolverFactory>((_, _) =>
        EmissionFixtures.Fake<ICalledMethodResolver>((_, _) => _called));

    private static CilInstruction Instruction(CilOperation operation, CilOperand? operand = null) =>
        new(0, 1, operation, operand ?? new CilOperand.None()) { OriginalOffset = 0x20 };

    private static CilMethodBody Body(params CilInstruction[] instructions) =>
        new(ValidationTestData.Method(), 1, [], [.. instructions, new(1, 2, CilOperation.Return, new CilOperand.None())]);
}
