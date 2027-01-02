// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Wasm.Units;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Units;

// A unit keeps the models its answers name; a later compile must rebuild exactly the
// models the compiler would have built, through the same factories.
public sealed class UnitModelCodecTests
{
    // The query-kinds program adds function pointers, multidimensional arrays and open
    // generic parameters to the base program's shapes.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EveryModelAProgramNamesRoundTrips(bool kinds)
    {
        using var assets = TestAssets.Create();
        var assembly = kinds
            ? assets.CompileOptimizedUnsafeSource("ModelCodec", UnitQueryKindTests.Source)
            : assets.CompileOptimizedSource("ModelCodec", CompiledUnitRestoreTests.BaseSource);
        var options = new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Optimization: FinalWasmOptimization.O0);
        using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
        var program = NetWasmCompiler.Compile(services, options).Program;
        using var lease = services.GetRequiredService<IMetadataCompilationLoader>().Load(options.EntryAssemblyPath, options.ReferencePaths);
        var methods = services.GetRequiredService<IMethodRepositoryFactory>().Create(lease.Snapshot);
        var fields = services.GetRequiredService<IFieldRepositoryFactory>().Create(lease.Snapshot);
        var named = UnitQueryIdentities.Of(program.Methods.Values.Concat(program.ConstructedMethods.Values));

        var writer = new UnitModelWriter();
        foreach (var type in named.Types.Values) writer.Type(type);
        foreach (var method in named.Methods.Values) writer.Method(method);
        foreach (var field in named.Fields.Values) writer.Field(field);
        var reader = new UnitModelReader(writer.ToArray(), methods, fields);

        Assert.True(named.Types.Count > 20 && named.Methods.Count > 20, $"the program names too few models: {named.Types.Count} types, {named.Methods.Count} methods");
        if (kinds) Assert.Contains(named.Types.Values, type => type.Shape == CliTypeShape.FunctionPointer);
        foreach (var type in named.Types.Values) AssertSame(type, reader.Type()!);
        foreach (var method in named.Methods.Values)
        {
            var read = reader.Method();
            Assert.Equal(method.CanonicalName, read.CanonicalName);
            Assert.Equal(method.Definition.Key, read.Definition.Key);
            AssertSame(method.Signature, read.Signature, method.CanonicalName);
        }
        foreach (var field in named.Fields.Values)
        {
            var read = reader.Field();
            Assert.Equal(field.CanonicalName, read.CanonicalName);
            AssertSame(field.FieldType, read.FieldType);
        }
        Assert.True(reader.AtEnd);
    }

    // An enum a program only references is a value type of unknown storage in its metadata, and an integer where its definition
    // was read. Their names are the same, and so are those of what is made of them.
    [Fact]
    public void TypesThatDifferOnlyInAPartStayApart()
    {
        var referenced = CliTypeIdentity.Named(new("Library"), "", "Color", isValueType: true);
        var read = referenced.WithStackStorageType(CliTypeIdentity.Primitive("i4", CliValueKind.I4, isValueType: true));
        var list = CliTypeIdentity.Named(new("Library"), "", "List`1", isValueType: false);
        Func<CliTypeIdentity, CliTypeIdentity>[] made =
        [
            static part => part,
            CliTypeIdentity.SzArray,
            part => CliTypeIdentity.GenericInstantiation(list, [part]),
            part => CliTypeIdentity.GenericInstantiation(list, [CliTypeIdentity.GenericInstantiation(list, [part])]),
            part => CliTypeIdentity.Modified(list, part, isRequired: true),
            static part => CliTypeIdentity.FunctionPointer(new(0, 0, 1, new(part, [part]))),
            part => CliTypeIdentity.FunctionPointer(new(0, 0, 1, new(list, [part]))),
        ];
        var types = made.SelectMany(make => new[] { make(referenced), make(read), make(referenced) }).ToArray();
        var writer = new UnitModelWriter();
        foreach (var type in types) writer.Type(type);

        var reader = new UnitModelReader(writer.ToArray(), null!, null!);

        foreach (var type in types) Assert.Equal(type, reader.Type(), UnitTypeComparer.Instance);
        Assert.All(made, make => Assert.NotEqual(make(referenced), make(read), UnitTypeComparer.Instance));
        Assert.True(reader.AtEnd);
    }

    // A known-argument copy's fixed values are part of its identity: a unit that dropped them would restore the method,
    // which computes the same, so only the round trip shows it.
    [Fact]
    public void ACopyRoundTripsWithItsFixedValues()
    {
        var (copies, methods, fields, services) = Copies();
        using var _ = services;

        Assert.Contains(copies, copy => copy.KnownArguments!.Arguments.Any(static argument => argument.Value is KnownNull));
        Assert.Contains(copies, copy => copy.KnownArguments!.Arguments.Any(static argument => argument.Value is KnownExactObject));
        Assert.Contains(copies, copy => copy.KnownArguments!.Arguments.Any(static argument => argument.Value is KnownDelegateObject));
        RoundTrip(copies, methods, fields);
    }

    [Fact]
    public void ACopyRoundTripsWithItsFixedConstants()
    {
        var (copies, methods, fields, services) = Copies(KnownConstantCopyCompilationTests.Recursions);
        using var _ = services;

        Assert.Contains(copies, copy => copy.KnownArguments!.Arguments is [{ Value: KnownInt32 { Value: 4 } }]);
        RoundTrip(copies, methods, fields);
    }

    // A square, or what derives from it, passed to a method that tests for IShape, and a string to another.
    [Fact]
    public void ACopyRoundTripsWithItsTypeAnswers()
    {
        var (copies, methods, fields, services) = Copies("""
            public interface IShape { int Area(); }
            public class Square(int side) : IShape { public virtual int Area() => side * side; }
            public class Tile(int side) : Square(side) { public override int Area() => base.Area() + 1; }
            public static class EntryPoint
            {
                private static int Measure(object shape)
                {
                    if (shape is IShape known) return known.Area();
                    var sum = 0;
                    for (var index = 0; index < 9; index++) sum = sum * 31 + shape.GetHashCode();
                    return sum;
                }
                private static int Area(object shape) => shape is IShape known ? known.Area() : shape.GetHashCode();
                public static int Run(int input)
                {
                    var square = new Square(input); var text = input.ToString();
                    for (var index = 0; index < input; index++) { square = Next(square); text += index; }
                    return Measure(square) + Area(text);
                }
                private static Square Next(Square last) => last.Area() > 50 ? new Tile(1) : new Square(last.Area() + 1);
            }
            """);
        using var _ = services;
        var answers = copies.SelectMany(static copy => copy.KnownArguments!.Arguments).Select(static argument => argument.Value)
            .OfType<KnownTypeAnswers>().SelectMany(static value => value.Answers).ToArray();

        Assert.Contains(answers, static answer => answer.Passes);
        Assert.Contains(answers, static answer => !answer.Passes);
        RoundTrip(copies, methods, fields);
    }

    [Fact]
    public void ACopyRoundTripsWithTheClassOfAnArgumentThatMayBeNull()
    {
        var (copies, methods, fields, services) = Copies(ExactTypeCopyCompilationTests.Source(extended: false));
        using var _ = services;

        Assert.Contains(copies, static copy => copy.KnownArguments!.Arguments is [{ Value: KnownObjectOrNull }]);
        RoundTrip(copies, methods, fields);
    }

    [Fact]
    public void AMethodThatOnlyCreatesAnObjectRoundTrips()
    {
        var (copies, methods, fields, services) = Copies();
        using var _ = services;

        RoundTrip([copies[0].WithoutKnownArguments() with { CreatesOnly = true }], methods, fields);
    }

    private static void RoundTrip(MethodInstanceModel[] copies, IMethodRepository methods, IFieldRepository fields)
    {
        var writer = new UnitModelWriter();
        foreach (var copy in copies) writer.Method(copy);
        var reader = new UnitModelReader(writer.ToArray(), methods, fields);
        foreach (var copy in copies)
        {
            var read = reader.Method();
            Assert.Equal(copy.CanonicalName, read.CanonicalName);
            Assert.Equal(copy.KnownArguments, read.KnownArguments);
        }
        Assert.True(reader.AtEnd);
    }

    // What a copy fixes, what it returns, and that it only creates are told apart and read back together.
    [Fact]
    public void ACopyThatReturnsArgumentsReadsBackWhole()
    {
        var (copies, methods, fields, services) = Copies();
        using var _ = services;
        var known = copies[0];
        var returning = known with
        {
            CreatesOnly = true,
            ReturnedArguments = new([0], [CliTypeIdentity.Primitive("i4", CliValueKind.I4)], known.Signature),
        };
        MethodInstanceModel[] written = [returning, returning with { KnownArguments = null }, known, known with { KnownArguments = null, CreatesOnly = true }];
        var writer = new UnitModelWriter();
        foreach (var method in written) writer.Method(method);
        var reader = new UnitModelReader(writer.ToArray(), methods, fields);

        foreach (var expected in written)
        {
            var read = reader.Method();
            Assert.Equal(expected.CanonicalName, read.CanonicalName);
            Assert.Equal(expected.CreatesOnly, read.CreatesOnly);
            Assert.Equal(expected.KnownArguments, read.KnownArguments);
            Assert.Equal(expected.ReturnedArguments, read.ReturnedArguments);
            Assert.Equal(expected.ReturnedArguments?.Values, read.ReturnedArguments?.Values);
            if (expected.ReturnedArguments is { } returned) AssertSame(returned.Signature, read.ReturnedArguments!.Signature, expected.CanonicalName);
        }
        Assert.True(reader.AtEnd);
    }

    [Fact]
    public void AKnownValueOfNoKnownKindIsRefused()
    {
        var (copies, methods, fields, services) = Copies();
        using var _ = services;
        var writer = new UnitModelWriter();
        // The copy that fixes its one argument to null ends with that value's kind.
        writer.Method(copies.Single(static copy => copy.KnownArguments!.Arguments is [{ Value: KnownNull }]));
        var bytes = writer.ToArray();
        bytes[^1] = 7;

        Assert.Throws<InvalidDataException>(() => new UnitModelReader(bytes, methods, fields).Method());
    }

    private static (MethodInstanceModel[] Copies, IMethodRepository Methods, IFieldRepository Fields, IDisposable Services) Copies(
        string source = KnownArgumentCopyCompilationTests.Source)
    {
        var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("ModelCodec", source);
        var options = new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Optimization: FinalWasmOptimization.O1, OptimizationOverrides: KnownConstantCopyCompilationTests.CopiesOnly);
        var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
        var program = NetWasmCompiler.Compile(services, options).Program;
        var lease = services.GetRequiredService<IMetadataCompilationLoader>().Load(options.EntryAssemblyPath, options.ReferencePaths);
        var copies = program.ConstructedMethods.Values.Select(static body => body.Method)
            .Where(static method => method.KnownArguments is not null)
            .ToArray();
        return (copies, services.GetRequiredService<IMethodRepositoryFactory>().Create(lease.Snapshot),
            services.GetRequiredService<IFieldRepositoryFactory>().Create(lease.Snapshot),
            new Disposables(lease, services, assets));
    }

    private sealed class Disposables(params IDisposable[] disposables) : IDisposable
    {
        public void Dispose()
        {
            foreach (var disposable in disposables) disposable.Dispose();
        }
    }

    private static void AssertSame(CliTypeIdentity expected, CliTypeIdentity actual)
    {
        Assert.Equal(expected.CanonicalName, actual.CanonicalName);
        var context = expected.CanonicalName;
        Assert.True(expected.Shape == actual.Shape, context);
        Assert.True(expected.StackKind == actual.StackKind, context);
        Assert.True(expected.IsValueType == actual.IsValueType, context);
        Assert.True(expected.Assembly == actual.Assembly, context);
        Assert.True(expected.FullName == actual.FullName, context);
        Assert.True(expected.GenericParameterIndex == actual.GenericParameterIndex, context);
        Assert.True(expected.ArrayRank == actual.ArrayRank, context);
        Assert.True(expected.IsRequiredModifier == actual.IsRequiredModifier, context);
        Assert.True(Equals(expected.StackStorageType, actual.StackStorageType), context);
        Assert.True(Equals(expected.ElementType, actual.ElementType), context);
        Assert.True(Equals(expected.CustomModifier, actual.CustomModifier), context);
        Assert.True(expected.TypeArguments.SequenceEqual(actual.TypeArguments), context);
        Assert.True(Equals(expected.FunctionPointerSignature?.Signature.ReturnSignatureType,
            actual.FunctionPointerSignature?.Signature.ReturnSignatureType), context);
    }

    private static void AssertSame(MethodSignatureModel expected, MethodSignatureModel actual, string context)
    {
        Assert.True(expected.ReturnType == actual.ReturnType, context);
        Assert.True(expected.ParameterTypes.SequenceEqual(actual.ParameterTypes), context);
        Assert.True(Equals(expected.ReturnSignatureType, actual.ReturnSignatureType), context);
        Assert.True(expected.ParameterSignatureTypes.SequenceEqual(actual.ParameterSignatureTypes), context);
    }
}
