// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.ComponentModel.Raw;

namespace NetWasm.Compiler.ComponentModel.Tests.Raw;

public sealed class RawModuleLinkInputValidatorTests
{
    [Theory]
    [InlineData("wasm32")]
    [InlineData("wasm64")]
    public void DelegatesExistingInputChecksWithoutComponentEntryPoint(string width)
    {
        var inputs = new RecordingInputs();
        var request = new RawModuleLinkRequest("application", "runtime", "output", new(width, "0.3", "utf8"));
        request = request with { InternalRuntimeExports = [new("native", 0), new("__heap_base", 3)] };
        var validator = CreateValidator(inputs);

        validator.Validate(request);

        Assert.Equal(new ComponentCoreModuleLinkRequest("application", "runtime", "output", request.Target), inputs.Request);
    }

    [Theory]
    [InlineData("wasm16", "0.3", "utf8")]
    [InlineData("wasm32", "0.2", "utf8")]
    [InlineData("wasm64", "0.2", "utf8")]
    [InlineData("wasm32", "0.3", "utf16")]
    public void RejectsUnsupportedTargetBeforeInputAccess(string width, string wasi, string encoding)
    {
        var inputs = new RecordingInputs();
        var validator = CreateValidator(inputs);

        var refused = Assert.Throws<CompilerException>(() =>
            validator.Validate(new("application", "runtime", "output", new(width, wasi, encoding))));

        Assert.Contains("requires a WASI 0.3 UTF-8 wasm32 or wasm64 target", refused.Message, StringComparison.Ordinal);

        Assert.Null(inputs.Request);
    }

    [Theory]
    [InlineData("same", "./same", "output")]
    [InlineData("same", "runtime", "./same")]
    [InlineData("application", "same", "./same")]
    [InlineData("SAME", "runtime", "same")]
    public void RejectsPortablePathCollisionsBeforeInputAccess(string application, string runtime, string output)
    {
        var inputs = new RecordingInputs();
        var validator = CreateValidator(inputs);

        Assert.Throws<CompilerException>(() => validator.Validate(new(application, runtime, output, ComponentTarget.Wasm32Wasi03)));

        Assert.Null(inputs.Request);
    }

    [Fact]
    public void RejectsMissingInputsBeforeDelegation()
    {
        var inputs = new RecordingInputs();
        var validator = CreateValidator(inputs);
        var request = new RawModuleLinkRequest("application", "runtime", "output", ComponentTarget.Wasm32Wasi03);

        Assert.Throws<ArgumentNullException>(() => new RawModuleLinkInputValidator(null!));
        Assert.Throws<ArgumentNullException>(() => validator.Validate(null!));
        Assert.Throws<ArgumentNullException>(() => validator.Validate(request with { Target = null! }));
        Assert.Throws<ArgumentNullException>(() => validator.Validate(request with { ApplicationModulePath = null! }));
        Assert.Throws<ArgumentException>(() => validator.Validate(request with { RuntimeModulePath = " " }));
        Assert.Throws<ArgumentException>(() => validator.Validate(request with { OutputPath = "" }));
        Assert.Null(inputs.Request);
    }

    [Fact]
    public void PreservesInputFailure()
    {
        var failure = new InvalidOperationException();
        var inputs = new RecordingInputs { Failure = failure };
        var validator = CreateValidator(inputs);

        Assert.Same(failure, Assert.Throws<InvalidOperationException>(() => validator.Validate(
            new("application", "runtime", "output", ComponentTarget.Wasm64Wasi03))));
        Assert.NotNull(inputs.Request);
    }

    private static IRawModuleLinkInputValidator CreateValidator(RecordingInputs inputs) =>
        Assert.IsAssignableFrom<IRawModuleLinkInputValidator>(new RawModuleLinkInputValidator(inputs));

    [Fact]
    public void InvalidExportFactsRejectBeforeAccessingInputFiles()
    {
        var inputs = new RecordingInputs();
        var validator = CreateValidator(inputs);
        var request = new RawModuleLinkRequest("application", "runtime", "output", ComponentTarget.Wasm32Wasi03);
        foreach (var exports in new System.Collections.Immutable.ImmutableArray<WasmInternalExport>[]
        {
            default, [null!], [new(" ", 0)], [new("n\0", 0)], [new("n\r", 0)], [new("n\n", 0)],
            [new("n", 2)], [new("n", 0), new("n", 0)],
        }) Assert.Throws<CompilerException>(() => validator.Validate(request with { InternalRuntimeExports = exports }));
        Assert.Throws<CompilerException>(() => validator.Validate(request with
        {
            InternalApplicationExports = default,
        }));
        Assert.Throws<CompilerException>(() => validator.Validate(request with
        {
            InternalRuntimeExports = [new("same", 0)],
            InternalApplicationExports = [new("same", 0)],
        }));
        Assert.Null(inputs.Request);
    }

    // A lazily loaded piece (code splitting) needs both of its paths before any input is read.
    [Fact]
    public void RejectsAnIncompletePieceBeforeInputAccess()
    {
        var inputs = new RecordingInputs();
        var validator = CreateValidator(inputs);
        var request = new RawModuleLinkRequest("application", "runtime", "output", ComponentTarget.Wasm32Wasi03);
        foreach (var pieces in new System.Collections.Immutable.ImmutableArray<RawModuleLinkPiece>[]
        {
            default, [null!], [new(" ", "piece.wasm")], [new("piece.core.wasm", "")],
        }) Assert.Throws<CompilerException>(() => validator.Validate(request with { Pieces = pieces }));
        Assert.Null(inputs.Request);
    }

    // No two of the application, runtime, output and piece paths may name the same file, so no write overwrites an input
    // or another piece's output.
    [Theory]
    [InlineData("application", "piece.wasm")]
    [InlineData("piece.core.wasm", "./OUTPUT")]
    [InlineData("piece.core.wasm", "piece.core.wasm")]
    [InlineData("piece.core.wasm", "other.wasm")]
    public void RejectsAPiecePathThatCollidesBeforeInputAccess(string module, string output)
    {
        var inputs = new RecordingInputs();
        var validator = CreateValidator(inputs);

        Assert.Throws<CompilerException>(() => validator.Validate(
            new RawModuleLinkRequest("application", "runtime", "output", ComponentTarget.Wasm32Wasi03)
            {
                Pieces = [new(module, output), new("other.core.wasm", "other.wasm")],
            }));

        Assert.Null(inputs.Request);
    }

    [Fact]
    public void RejectsAMissingPieceBeforeDelegation()
    {
        var directory = Directory.CreateTempSubdirectory("netwasm-raw-pieces-");
        try
        {
            var present = Path.Combine(directory.FullName, "present.core.wasm");
            File.WriteAllBytes(present, []);
            var missing = Path.Combine(directory.FullName, "missing.core.wasm");
            var inputs = new RecordingInputs();
            var validator = CreateValidator(inputs);
            var request = new RawModuleLinkRequest("application", "runtime", "output", ComponentTarget.Wasm32Wasi03);

            var failure = Assert.Throws<CompilerException>(() => validator.Validate(request with
            {
                Pieces =
                [
                    new(present, Path.Combine(directory.FullName, "present.wasm")),
                    new(missing, Path.Combine(directory.FullName, "missing.wasm")),
                ],
            }));
            Assert.Contains(missing, failure.Message, StringComparison.Ordinal);
            Assert.Null(inputs.Request);

            validator.Validate(request with { Pieces = [new(present, Path.Combine(directory.FullName, "present.wasm"))] });
            Assert.Equal(new ComponentCoreModuleLinkRequest("application", "runtime", "output", request.Target), inputs.Request);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    private sealed class RecordingInputs : IComponentCoreModuleInputValidator
    {
        public ComponentCoreModuleLinkRequest? Request { get; private set; }
        public Exception? Failure { get; init; }

        public void Validate(ComponentCoreModuleLinkRequest request)
        {
            Request = request;
            if (Failure is not null) throw Failure;
        }
    }
}
