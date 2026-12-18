// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.UnsafeAccessors;
using NetWasm.Compiler.Metadata.UnsafeAccessors;

namespace NetWasm.Compiler.Metadata.Tests;

public sealed class UnsafeAccessorBodyBuilderTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public void ConstructorForwardsEveryArgumentAndReturnsAllocatedObject(int count)
    {
        var accessor = Method("Create", true, count);
        var target = Method(".ctor", false, count);
        var body = Builder().Build(accessor, new UnsafeAccessorBinding.Constructor(target));

        AssertBody(body, accessor, Math.Max(1, count));
        Assert.Equal(Enumerable.Range(0, count), body.Instructions.Take(count)
            .Select(instruction => Assert.IsType<CilOperand.Index>(instruction.Operand).Value));
        Assert.All(body.Instructions.Take(count), instruction => Assert.Equal(CilOperation.LoadArgument, instruction.Operation));
        Assert.Equal(CilOperation.NewObject, body.Instructions[^2].Operation);
        Assert.Same(target, Assert.IsType<CilOperand.MethodInstance>(body.Instructions[^2].Operand).Value);
        Assert.Equal(CilOperation.Return, body.Instructions[^1].Operation);
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(false, 3)]
    [InlineData(true, 1)]
    [InlineData(true, 3)]
    public void MethodPreservesInstanceNullCheckAndSkipsOnlyStaticOwner(bool isStatic, int count)
    {
        var accessor = Method("Access", true, count);
        var target = Method("Target", isStatic, count - 1);
        var body = Builder().Build(accessor, new UnsafeAccessorBinding.Method(target));
        var first = isStatic ? 1 : 0;

        AssertBody(body, accessor, Math.Max(1, count - first));
        Assert.Equal(Enumerable.Range(first, count - first), body.Instructions[..^2]
            .Select(instruction => Assert.IsType<CilOperand.Index>(instruction.Operand).Value));
        Assert.All(body.Instructions[..^2], instruction => Assert.Equal(CilOperation.LoadArgument, instruction.Operation));
        Assert.Equal(isStatic ? CilOperation.Call : CilOperation.CallVirtual, body.Instructions[^2].Operation);
        Assert.Same(target, Assert.IsType<CilOperand.MethodInstance>(body.Instructions[^2].Operand).Value);
        Assert.Equal(CilOperation.Return, body.Instructions[^1].Operation);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FieldReturnsAnAliasAndSkipsStaticOwner(bool isStatic)
    {
        var accessor = Method("Field", true, 1);
        var definition = new FieldDefinitionModel(new(new("Test"), 0x04000001),
            accessor.Definition.DeclaringType, "Value", CliValueKind.I4, isStatic);
        var target = new FieldInstanceModel(definition, accessor.DeclaringType, definition.SignatureType);
        var body = Builder().Build(accessor, new UnsafeAccessorBinding.Field(target));

        AssertBody(body, accessor, 1);
        Assert.Equal(isStatic ? 2 : 3, body.Instructions.Length);
        if (!isStatic)
        {
            Assert.Equal(CilOperation.LoadArgument, body.Instructions[0].Operation);
            Assert.Equal(0, Assert.IsType<CilOperand.Index>(body.Instructions[0].Operand).Value);
        }

        Assert.Equal(isStatic ? CilOperation.LoadStaticFieldAddress : CilOperation.LoadFieldAddress,
            body.Instructions[^2].Operation);
        Assert.Same(target, Assert.IsType<CilOperand.FieldInstance>(body.Instructions[^2].Operand).Value);
        Assert.Equal(CilOperation.Return, body.Instructions[^1].Operation);
    }

    [Fact]
    public void BindingFailureConstructsAndThrowsManagedExceptionWithoutReadingArguments()
    {
        var accessor = Method("Bad", true, 2);
        var exception = Method(".ctor", false, 0);
        var body = Builder().Build(accessor, new UnsafeAccessorBinding.Failure(exception));

        AssertBody(body, accessor, 1);
        Assert.Collection(body.Instructions,
            instruction =>
            {
                Assert.Equal(CilOperation.NewObject, instruction.Operation);
                Assert.Same(exception, Assert.IsType<CilOperand.MethodInstance>(instruction.Operand).Value);
            },
            instruction =>
            {
                Assert.Equal(CilOperation.Throw, instruction.Operation);
                Assert.IsType<CilOperand.None>(instruction.Operand);
            });
    }

    // A failure whose exception takes arguments loads each constant before constructing it.
    [Fact]
    public void BindingFailureLoadsItsConstructorsConstantArguments()
    {
        var accessor = Method("Bad", true, 2);
        var exception = Method(".ctor", false, 2);
        var body = Builder().Build(accessor, new UnsafeAccessorBinding.Failure(exception)
        {
            Arguments = [new CilOperand.UserString("message"), new CilOperand.ConstantI4(-7)],
        });

        AssertBody(body, accessor, 2);
        Assert.Equal([CilOperation.LoadString, CilOperation.LoadInt32, CilOperation.NewObject, CilOperation.Throw],
            body.Instructions.Select(instruction => instruction.Operation));
        Assert.Equal("message", Assert.IsType<CilOperand.UserString>(body.Instructions[0].Operand).Value);
        Assert.Equal(-7, Assert.IsType<CilOperand.ConstantI4>(body.Instructions[1].Operand).Value);
    }

    [Fact]
    public void BindingFailureArgumentsAreStringsOrInt32s()
    {
        var failure = new UnsafeAccessorBinding.Failure(Method(".ctor", false, 1))
        {
            Arguments = [new CilOperand.ConstantI8(1)],
        };
        Assert.Throws<ArgumentException>(() => Builder().Build(Method("Bad", true, 1), failure));
    }

    // A single-dimensional array takes its length; a multidimensional one its lengths, or lower bounds and lengths.
    [Theory]
    [InlineData("sz", 1, CilOperation.NewArray)]
    [InlineData("md", 2, CilOperation.NewRectangularArray)]
    [InlineData("md", 4, CilOperation.NewBoundedRectangularArray)]
    public void ArrayConstructorsAllocateTheArrayFromTheirArguments(string shape, int arguments, CilOperation allocation)
    {
        var integer = CliTypeIdentity.FromStackKind(CliValueKind.I4);
        var array = shape == "sz" ? CliTypeIdentity.SzArray(integer) : CliTypeIdentity.Array(integer, 2);
        var accessor = Method(".ctor", true, arguments);
        var body = Builder().Build(accessor, new UnsafeAccessorBinding.ArrayConstructor(array, arguments));

        AssertBody(body, accessor, arguments);
        Assert.Equal([.. Enumerable.Repeat(CilOperation.LoadArgument, arguments), allocation, CilOperation.Return],
            body.Instructions.Select(instruction => instruction.Operation));
        Assert.Equal(Enumerable.Range(0, arguments),
            body.Instructions.Take(arguments).Select(instruction => Assert.IsType<CilOperand.Index>(instruction.Operand).Value));
        Assert.Equal(shape == "sz" ? integer : array,
            Assert.IsType<CilOperand.TypeIdentity>(body.Instructions[arguments].Operand).Value);
    }

    // Each further length allocates every element of the level above, in a loop that runs as many times as that
    // level's length, so a zero length reads none of the lengths below it.
    [Fact]
    public void JaggedArrayConstructorsAllocateEachLevelsElementsInALoop()
    {
        var integer = CliTypeIdentity.FromStackKind(CliValueKind.I4);
        var inner = CliTypeIdentity.Array(integer, 2);
        var middle = CliTypeIdentity.SzArray(inner);
        var outer = CliTypeIdentity.SzArray(middle);
        var accessor = Method(".ctor", true, 4);
        var body = Builder().Build(accessor, new UnsafeAccessorBinding.ArrayConstructor(outer, 4));

        Assert.Equal(6, body.MaxStack);
        Assert.Equal([outer, integer, middle, integer], body.LocalSignatureTypes);
        Assert.Equal([CliValueKind.ManagedReference, CliValueKind.I4, CliValueKind.ManagedReference, CliValueKind.I4],
            body.Locals);
        var operations = body.Instructions.Select(instruction => instruction.Operation).ToArray();
        Assert.Equal(
        [
            CilOperation.LoadArgument, CilOperation.NewArray, CilOperation.StoreLocal, CilOperation.LoadInt32,
            CilOperation.StoreLocal, CilOperation.Branch,
            CilOperation.LoadLocal, CilOperation.LoadLocal,
            CilOperation.LoadArgument, CilOperation.NewArray, CilOperation.StoreLocal, CilOperation.LoadInt32,
            CilOperation.StoreLocal, CilOperation.Branch,
            CilOperation.LoadLocal, CilOperation.LoadLocal,
            CilOperation.LoadArgument, CilOperation.LoadArgument, CilOperation.NewRectangularArray,
            CilOperation.StoreArrayElementReference,
            CilOperation.LoadLocal, CilOperation.LoadInt32, CilOperation.Add, CilOperation.StoreLocal,
            CilOperation.LoadLocal, CilOperation.LoadArgument, CilOperation.BranchIfLessThanSigned,
            CilOperation.LoadLocal,
            CilOperation.StoreArrayElementReference,
            CilOperation.LoadLocal, CilOperation.LoadInt32, CilOperation.Add, CilOperation.StoreLocal,
            CilOperation.LoadLocal, CilOperation.LoadArgument, CilOperation.BranchIfLessThanSigned,
            CilOperation.LoadLocal, CilOperation.Return,
        ], operations);
        int Target(int index) => Assert.IsType<CilOperand.BranchTarget>(body.Instructions[index].Operand).Offset;
        int Argument(int index) => Assert.IsType<CilOperand.Index>(body.Instructions[index].Operand).Value;
        // Each branch to its condition, and each condition back to its loop, against its own level's length.
        Assert.Equal(33, Target(5));
        Assert.Equal(24, Target(13));
        Assert.Equal(14, Target(26));
        Assert.Equal(6, Target(35));
        Assert.Equal([0, 1, 2, 3, 1, 0], [Argument(0), Argument(8), Argument(16), Argument(17), Argument(25), Argument(34)]);
        Assert.Equal(middle, Assert.IsType<CilOperand.TypeIdentity>(body.Instructions[1].Operand).Value);
        Assert.Equal(inner, Assert.IsType<CilOperand.TypeIdentity>(body.Instructions[9].Operand).Value);
        Assert.Equal(inner, Assert.IsType<CilOperand.TypeIdentity>(body.Instructions[18].Operand).Value);
    }

    // An UnsafeAccessorTypeAttribute argument is declared object, so it is cast to the type the target takes.
    [Theory]
    [InlineData("constructor")]
    [InlineData("static-method")]
    [InlineData("instance-method")]
    [InlineData("instance-field")]
    public void TranslatedArgumentsAreCastToTheTargetsTypes(string shape)
    {
        var target = Method(shape == "constructor" ? ".ctor" : "Target", shape == "static-method", 2);
        var translated = shape is "constructor" or "static-method" ? 1 : 0;
        var names = new string?[translated + 2];
        names[translated + 1] = "Test.Owner, Test";
        var accessor = Translated(Method("Access", true, shape switch { "constructor" => 2, "instance-field" => 1, _ => 3 }), names);
        var field = new FieldInstanceModel(new FieldDefinitionModel(new(new("Test"), 0x04000001),
            accessor.Definition.DeclaringType, "Value", CliValueKind.I4, false), target.DeclaringType,
            CliTypeIdentity.FromStackKind(CliValueKind.I4));
        UnsafeAccessorBinding binding = shape switch
        {
            "constructor" => new UnsafeAccessorBinding.Constructor(target),
            "instance-field" => new UnsafeAccessorBinding.Field(field),
            _ => new UnsafeAccessorBinding.Method(target),
        };

        var body = Builder().Build(accessor, binding);

        var load = body.Instructions.Single(instruction => instruction.Operation == CilOperation.LoadArgument &&
            ((CilOperand.Index)instruction.Operand).Value == translated);
        var cast = body.Instructions[load.Offset + 1];
        Assert.Equal(CilOperation.CastClass, cast.Operation);
        var expected = shape switch
        {
            "constructor" => target.Signature.ParameterSignatureTypes[1],
            "static-method" => target.Signature.ParameterSignatureTypes[0],
            _ => target.DeclaringType,
        };
        Assert.Equal(expected, Assert.IsType<CilOperand.TypeIdentity>(cast.Operand).Value);
        Assert.Single(body.Instructions, instruction => instruction.Operation == CilOperation.CastClass);
    }

    // Desktop's accessor reads a translated byref's object into a local of the named type (casting a class, unboxing a
    // value type), passes the local's address and, after the target returns, stores the local back through the
    // caller's byref unless the parameter is marked In; a pointer passes unchecked (unsafeaccessors.cpp, EmitTypeCheck).
    [Theory]
    [InlineData("method")]
    [InlineData("constructor")]
    [InlineData("value-receiver")]
    public void TranslatedByRefsPassACheckedLocalAndStoreItBackUnlessIn(string shape)
    {
        var assembly = new AssemblyIdentity("Test");
        var owner = CliTypeIdentity.Named(assembly, "Test", "Owner", false);
        var value = CliTypeIdentity.Named(assembly, "Test", "Value", true);
        var objectType = CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference);
        var byRefObject = CliTypeIdentity.ManagedByReference(objectType);
        var voidPointer = CliTypeIdentity.UnmanagedPointer(CliTypeIdentity.FromStackKind(CliValueKind.Void));
        var receiver = shape == "value-receiver";
        var targetSignature = receiver
            ? new MethodSignatureModel(CliTypeIdentity.FromStackKind(CliValueKind.I4), [])
            : new MethodSignatureModel(CliTypeIdentity.FromStackKind(CliValueKind.I4),
                [CliTypeIdentity.ManagedByReference(owner), CliTypeIdentity.ManagedByReference(value), CliTypeIdentity.UnmanagedPointer(owner)]);
        var target = new MethodInstanceModel(new MethodDefinitionModel(new(assembly, 0x06000002), new(assembly, 0x02000001),
            shape == "constructor" ? ".ctor" : "Target", false, targetSignature, 0), receiver ? value : owner, [], targetSignature);
        var accessorSignature = receiver
            ? new MethodSignatureModel(CliTypeIdentity.FromStackKind(CliValueKind.I4), [byRefObject])
            : shape == "constructor"
                ? new MethodSignatureModel(objectType, [byRefObject, byRefObject, voidPointer])
                : new MethodSignatureModel(CliTypeIdentity.FromStackKind(CliValueKind.I4), [objectType, byRefObject, byRefObject, voidPointer]);
        var accessorDefinition = new MethodDefinitionModel(new(assembly, 0x06000001), new(assembly, 0x02000002), "Access",
            true, accessorSignature, 0)
        {
            UnsafeAccessor = new(1, null, false, false, receiver
                ? new([null, "Test.Value&"]) { InParameters = [0] }
                : shape == "constructor"
                    ? new([null, "Test.Owner&", "Test.Value&", "Test.Owner*"]) { InParameters = [1] }
                    : new([null, null, "Test.Owner&", "Test.Value&", "Test.Owner*"]) { InParameters = [2] }),
        };
        var accessor = new MethodInstanceModel(accessorDefinition, owner, [], accessorSignature);
        UnsafeAccessorBinding binding = shape == "constructor"
            ? new UnsafeAccessorBinding.Constructor(target)
            : new UnsafeAccessorBinding.Method(target);

        var body = Builder().Build(accessor, binding);

        var first = shape == "constructor" ? 0 : receiver ? 0 : 1;
        var expected = new List<(CilOperation, object?)>();
        if (!receiver && shape != "constructor") expected.Add((CilOperation.LoadArgument, 0));
        void Checked(int argument, int local, CliTypeIdentity type) => expected.AddRange(
        [
            (CilOperation.LoadArgument, argument), (CilOperation.LoadObject, objectType),
            (type.IsValueType ? CilOperation.UnboxAny : CilOperation.CastClass, type),
            (CilOperation.StoreLocal, local), (CilOperation.LoadLocalAddress, local),
        ]);
        if (receiver)
        {
            Checked(0, 0, value);
            expected.Add((CilOperation.CallVirtual, target));
        }
        else
        {
            Checked(first, 0, owner);
            Checked(first + 1, 1, value);
            expected.Add((CilOperation.LoadArgument, first + 2));
            expected.Add((shape == "constructor" ? CilOperation.NewObject : CilOperation.CallVirtual, target));
            expected.AddRange([(CilOperation.LoadArgument, first), (CilOperation.LoadLocal, 0), (CilOperation.StoreObject, objectType)]);
        }
        expected.Add((CilOperation.Return, null));
        Assert.Equal(expected, body.Instructions.Select(instruction => (instruction.Operation, Operand(instruction.Operand))));
        Assert.Equal(receiver ? [value] : new[] { owner, value }, body.LocalSignatureTypes);
        Assert.Equal(receiver ? [CliValueKind.ValueType] : new[] { CliValueKind.ManagedReference, CliValueKind.ValueType }, body.Locals);
        Assert.Equal(receiver ? 1 : shape == "constructor" ? 3 : 4, body.MaxStack);

        static object? Operand(CilOperand operand) => operand switch
        {
            CilOperand.Index index => index.Value,
            CilOperand.TypeIdentity type => type.Value,
            CilOperand.MethodInstance method => method.Value,
            _ => null,
        };
    }

    [Fact]
    public void MissingInputsFailAtTheBuilderBoundary()
    {
        var accessor = Method("Accessor", true, 0);
        var binding = new UnsafeAccessorBinding.Constructor(accessor);
        Assert.Throws<ArgumentNullException>(() => Builder().Build(null!, binding));
        Assert.Throws<ArgumentNullException>(() => Builder().Build(accessor, null!));
    }

    private static IUnsafeAccessorBodyBuilder Builder() => Assert.IsAssignableFrom<IUnsafeAccessorBodyBuilder>(new UnsafeAccessorBodyBuilder());

    private static MethodInstanceModel Method(string name, bool isStatic, int parameterCount)
    {
        var signature = new MethodSignatureModel(CliValueKind.I4,
            [.. Enumerable.Repeat(CliValueKind.I4, parameterCount)]);
        var definition = new MethodDefinitionModel(new(new("Test"), 0x06000001),
            new(new("Test"), 0x02000001), name, isStatic, signature, 0);
        return new MethodInstanceModel(definition,
            CliTypeIdentity.Named(new("Test"), "Test", "Owner", false), [], signature);
    }

    private static MethodInstanceModel Translated(MethodInstanceModel method, string?[] names) =>
        method with
        {
            Definition = method.Definition with
            {
                UnsafeAccessor = new(1, null, false, false, new([.. names])),
            },
        };

    private static void AssertBody(CilMethodBody body, MethodInstanceModel accessor, int maxStack)
    {
        Assert.Same(accessor.Definition, body.Method);
        Assert.Same(accessor, body.MethodInstance);
        Assert.Equal(maxStack, body.MaxStack);
        Assert.Empty(body.Locals);
        Assert.Empty(body.LocalSignatureTypes);
        Assert.Empty(body.ExceptionRegions);
        Assert.Equal(Enumerable.Range(0, body.Instructions.Length), body.Instructions.Select(instruction => instruction.Offset));
        Assert.Equal(Enumerable.Range(1, body.Instructions.Length), body.Instructions.Select(instruction => instruction.NextOffset));
        Assert.All(body.Instructions, instruction => Assert.Null(instruction.OriginalOffset));
    }
}
