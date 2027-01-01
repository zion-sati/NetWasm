// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Text;
using NetWasm.Compiler.ComponentModel.Merging;
using NetWasm.Compiler.ComponentModel.NativeLibraries;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.ComponentModel.Tests.WasmModuleBytes;

namespace NetWasm.Compiler.ComponentModel.Tests.NativeLibraries;

public sealed class NativeLibraryLinkerTests
{
    private static readonly NativeLibraryLinkRequest Request =
        new(["add"], ["a.a"], 96, 3, WasmTarget.Wasm32, "obj");

    private readonly Recorder _recorder = new();

    [Fact]
    public void TheLibrariesAreLinkedAndMergedWithTheProgram()
    {
        Assert.Equal([9], Linker().Link([1], Request));

        Assert.Equal(Path.Combine("obj", "libraries.wasm"), _recorder.Workspace);
        var allowed = Path.Combine("work", "program-functions.txt");
        Assert.Equal((allowed, "a\nb"), _recorder.Written);
        Assert.Equal(["wasm-ld", allowed, Path.Combine("work", "libraries.wasm")], _recorder.Ran);
        Assert.Equal("work", Assert.Single(_recorder.Deleted));
        var merged = _recorder.Merged;
        Assert.Equal(["netwasm.runtime.v1", "netwasm.application.v1"], merged.Select(static input => input.Name));
        Assert.Equal([7], merged[0].Module);
        Assert.Equal((true, "__wasm_call_ctors"), (merged[0].HasInternalExports, merged[0].StartExport));
        Assert.Equal(("env", "netwasm.application.v1"), (merged[0].Redirection!.From, merged[0].Redirection!.To));
        Assert.Equal(["a", "b"], merged[0].Redirection!.Names.Order(StringComparer.Ordinal));
        Assert.Equal([1], merged[1].Module);
        Assert.Equal((false, null, null), (merged[1].HasInternalExports, merged[1].StartExport, merged[1].Redirection));
    }

    // A program that defines the allocator its library calls imports the functions from itself.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheProgramsOwnFunctionsAreTakenFromIt(bool archives)
    {
        _recorder.Expected = Request with { OwnFunctions = ["malloc", "free"], Archives = archives ? Request.Archives : [] };

        Assert.Equal([9], Linker().Link([1], _recorder.Expected));

        Assert.Equal(archives ? ["netwasm.runtime.v1", "netwasm.application.v1"] : ["netwasm.application.v1"],
            _recorder.Merged.Select(static input => input.Name));
        Assert.Equal(archives, _recorder.Ran.Length != 0);
        var redirection = _recorder.Merged[^1].Redirection!;
        Assert.Equal(("netwasm.runtime.v1", "netwasm.application.v1"), (redirection.From, redirection.To));
        Assert.Equal(["free", "malloc"], redirection.Names.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void AFailedLinkIsExplained()
    {
        _recorder.Result = new(1, "", "wasm-ld: error: a.o: undefined symbol: gone");

        Assert.Contains("'gone'", Assert.Throws<CompilerException>(() => Linker().Link([1], Request)).Message, StringComparison.Ordinal);
        Assert.Empty(_recorder.Merged);
        Assert.Single(_recorder.Deleted);
    }

    [Fact]
    public void EveryPartIsRequired()
    {
        Assert.Throws<ArgumentNullException>("program", () => Linker().Link(null!, Request));
        Assert.Throws<ArgumentNullException>("request", () => Linker().Link([1], null!));
        var constructor = Assert.Single(typeof(NativeLibraryLinker).GetConstructors());
        object[] parts = Parts();
        for (var index = 0; index < parts.Length; index++)
        {
            var missing = (object?[])parts.Clone();
            missing[index] = null;
            var failure = Assert.Throws<System.Reflection.TargetInvocationException>(() => constructor.Invoke(missing));
            Assert.Equal(constructor.GetParameters()[index].Name, Assert.IsType<ArgumentNullException>(failure.InnerException).ParamName);
        }
    }

    // The stack is below the data of both, and the table's first elements are the program's.
    [Theory]
    [InlineData(WasmTarget.Wasm32, 96, "-mwasm32", 1048576)]
    [InlineData(WasmTarget.Wasm64, 1048577, "-mwasm64", 1048592)]
    public void TheLinkerLeavesRoomForTheProgram(WasmTarget target, int dataEnd, string width, int dataStart)
    {
        var arguments = new NativeLibraryLinkArgumentBuilder().Build(
            Request with { Functions = ["add", "sum"], Archives = ["a.a", "b.a"], Target = target, StaticDataEnd = dataEnd }, "names", "out");

        Assert.Equal(
        [
            width, "-Bstatic", "--strip-all", "--no-entry", "--gc-sections", "--stack-first", "-z", "stack-size=1048576",
            $"--global-base={dataStart}", "--table-base=3", "--export-memory", "--export-table", "--export=__stack_pointer",
            "--export=__wasm_call_ctors", "--export=add", "--export=sum", "--allow-undefined-file=names", "a.a", "b.a", "-o", "out",
        ], arguments);
    }

    [Fact]
    public void TheArgumentsNeedTheirInputs()
    {
        var builder = new NativeLibraryLinkArgumentBuilder();
        Assert.Throws<ArgumentNullException>("request", () => builder.Build(null!, "names", "out"));
        Assert.Throws<ArgumentException>("allowedUndefinedPath", () => builder.Build(Request, "", "out"));
        Assert.Throws<ArgumentException>("outputPath", () => builder.Build(Request, "names", ""));
    }

    [Fact]
    public void OnlyFunctionsAreTheProgramsNames()
    {
        var module = Module(
            Section(1, Vec(FuncType([], []))),
            Section(3, Vec(U(0))),
            Section(5, Vec(Limits(1))),
            Section(7, Vec(Export("memory", 2, 0), Export("run", 0, 0))),
            Section(10, Vec(Body([]))));

        Assert.Equal(["run"], new ExportedFunctionNameReader().Read(module));
        Assert.Throws<ArgumentNullException>(() => new ExportedFunctionNameReader().Read(null!));
    }

    [Fact]
    public void AFailureNamesEachUndefinedFunctionOnce()
    {
        var failures = new NativeLibraryLinkFailureExplainer();

        var undefined = failures.Explain(new(1, "", "ld: error: a.o: undefined symbol: malloc\r\nld: error: b.o: undefined symbol: malloc\n" +
            "ld: error: b.o: undefined symbol: free\n")).Diagnostic;
        Assert.Equal(DiagnosticCode.NativeInterop, undefined.Code);
        Assert.StartsWith("the program's native libraries use 'free', 'malloc', which nothing defines", undefined.Message, StringComparison.Ordinal);
        Assert.Equal("the program's native libraries do not link: ld: error: bad object",
            failures.Explain(new(1, "", "ld: error: bad object\n")).Diagnostic.Message);
        Assert.Throws<ArgumentNullException>("result", () => failures.Explain(null!));
    }

    private NativeLibraryLinker Linker() =>
        (NativeLibraryLinker)Assert.Single(typeof(NativeLibraryLinker).GetConstructors()).Invoke(Parts());

    private object[] Parts() =>
        [_recorder, _recorder, _recorder, _recorder, _recorder, _recorder, new NativeLibraryLinkFailureExplainer(), _recorder];

    private sealed class Recorder : INativeLibraryLinkArgumentBuilder, IExportedFunctionNameReader, IComponentPackageWorkspaceFactory,
        IDirectoryDeleter, IByteFileWriter, IByteFileReader, IExternalToolRunner, IWasmCoreModuleMerger
    {
        public NativeLibraryLinkRequest Expected { get; set; } = Request;
        public string? Workspace { get; private set; }
        public (string Path, string Text) Written { get; private set; }
        public string[] Ran { get; private set; } = [];
        public List<string> Deleted { get; } = [];
        public WasmMergeInput[] Merged { get; private set; } = [];
        public ToolResult Result { get; set; } = new(0, "", "");

        public ImmutableArray<string> Build(NativeLibraryLinkRequest request, string allowedUndefinedPath, string outputPath)
        {
            Assert.Same(Expected, request);
            return [allowedUndefinedPath, outputPath];
        }

        ImmutableHashSet<string> IExportedFunctionNameReader.Read(byte[] coreModule) => ["b", "a"];

        public ComponentPackageWorkspace Create(string outputPath)
        {
            Workspace = outputPath;
            return new(this, "work", "linked", "embedded", "unstripped", "component");
        }

        void IDirectoryDeleter.Delete(string path) => Deleted.Add(path);

        public void Write(string path, byte[] content) => Written = (path, Encoding.UTF8.GetString(content));

        byte[] IByteFileReader.Read(string path)
        {
            Assert.Equal(Ran[^1], path);
            return [7];
        }

        public ToolResult Run(string executable, IEnumerable<string> arguments)
        {
            Ran = [executable, .. arguments];
            return Result;
        }

        byte[] IWasmCoreModuleMerger.Merge(IReadOnlyList<WasmMergeInput> inputs, WasmExportSelection? exports, bool keepNames)
        {
            Merged = [.. inputs];
            return [9];
        }
    }
}
