// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions.AsyncExports;
using NetWasm.Compiler.Wasm.Emission.StructResults;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Tests.AsyncExports.AsyncExportFixtures;

namespace NetWasm.Compiler.Wasm.Tests.AsyncExports;

public sealed class AsyncExportFramePlannerTests
{
    private static readonly CliValueKind[] Always =
        [CliValueKind.ManagedReference, CliValueKind.I4, CliValueKind.ManagedAddress, CliValueKind.ManagedAddress, CliValueKind.I4];

    private static readonly CliValueKind[] ForReferences =
        [CliValueKind.ManagedAddress, CliValueKind.I4, CliValueKind.ManagedReference, CliValueKind.ManagedReference];

    // An array takes two Wasm parameters, so what follows it starts one later.
    [Fact]
    public void AtAJavaScriptBoundaryReferencesAreRootedInOrder()
    {
        var numbers = CliTypeIdentity.SzArray(CliTypeIdentity.Primitive("f8", CliValueKind.F8));
        var frame = Plan(Export(parameters: [Number, numbers, Text]));

        Assert.Equal([0, 1, 3, 4], frame.ParameterLocals);
        Assert.Equal(4, frame.TaskLocal);
        Assert.Equal([new(1, new(numbers, 0)), new(2, new(Text, 1))], frame.References);
        Assert.Null(frame.Converted);
        Assert.Equal([.. Always, .. ForReferences], frame.Locals);
    }

    // The converted values' frame comes after the references' locals when there are any.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ConvertedParametersHaveAFrameOfTheirOwn(bool reference)
    {
        var frame = Plan(Export(parameters: reference ? [Date, Text] : [Date]));

        Assert.Equal([0], frame.Converted!.Parameters.Keys);
        Assert.Equal([.. Always, .. reference ? ForReferences : [], CliValueKind.ManagedAddress], frame.Locals);
        Assert.Equal(frame.TaskLocal + frame.Locals.Length - 1, frame.ConvertedFrameLocal);
    }

    // Without a JavaScript boundary, or with an argument factory, nothing is converted; the factory's wrapper takes no parameters.
    [Theory]
    [InlineData(false, false, 2)]
    [InlineData(true, true, 0)]
    [InlineData(true, false, 0)]
    public void NothingElseIsConverted(bool factory, bool javaScript, int taskLocal)
    {
        var frame = Plan(Export(factory: factory, javaScript: javaScript, parameters: [Text, Date]));

        Assert.Empty(frame.References);
        Assert.Null(frame.Converted);
        Assert.Equal(taskLocal, frame.TaskLocal);
        Assert.Equal([0, 1, 2], frame.ParameterLocals);
        Assert.Equal(Always, frame.Locals);
    }

    // The fields a value task is returned by wait in the last locals.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AValueTasksFieldsComeLast(bool valueTask)
    {
        var frame = Plan(Export(valueTask: valueTask, parameters: [Date]));

        CliValueKind[] fields = valueTask ? [CliValueKind.ManagedReference, CliValueKind.I8] : [];
        Assert.Equal(fields, frame.ResultFieldKinds);
        Assert.Equal([.. Always, CliValueKind.ManagedAddress, .. fields], frame.Locals);
        Assert.Equal(frame.ConvertedFrameLocal + 1, frame.FirstResultFieldLocal);
    }

    [Fact]
    public void NeedsAnExport() => Assert.Throws<ArgumentNullException>(() => Plan(null!));

    [Fact]
    public void EveryPartIsRequired()
    {
        var valueFrames = new JavaScriptValueFramePlanner(new RecordingLayoutProvider());
        Assert.Throws<ArgumentNullException>("valueFrames", () => new AsyncExportFramePlanner(null!, new TwoFields()));
        Assert.Throws<ArgumentNullException>("resultConventions", () => new AsyncExportFramePlanner(valueFrames, null!));
    }

    private static AsyncExportFrame Plan(AsyncExport export) =>
        new AsyncExportFramePlanner(new JavaScriptValueFramePlanner(new RecordingLayoutProvider()), new TwoFields()).Plan(export);

    private sealed class TwoFields : IValueTypeResultConventionFactory, IValueTypeResultConvention
    {
        public ImmutableArray<CliValueKind> FieldLocalKinds => [CliValueKind.ManagedReference, CliValueKind.I8];

        public IValueTypeResultConvention Create(CliTypeIdentity returnType)
        {
            Assert.Equal(ReturnedValueTask, returnType);
            return this;
        }

        public void Emit(IWasmInstructionWriter code, Action<IWasmInstructionWriter> emitDestination, ValueTypeResultSite site,
            Action<IWasmInstructionWriter> emitCall) => throw new NotSupportedException();
    }
}
