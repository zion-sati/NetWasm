// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// The exception types' default messages and HResults, the messages a null message falls back to, parameter names and
// actual values in argument exceptions (the ThrowIf helpers' included), disposed object names, missing members, type
// initializers, switch expressions and cancellation. Every expected value is what desktop .NET 11 returns for the same
// source (it returns 42 there). The exceptions the runtime raises (a null dereference, an index, a division by zero, a
// checked overflow, a cast, an array store) carry the same messages and HResults. Left out: messages that come from the
// base Exception's type name or name the types of a failed cast, and the file-load wording a file name gives, which is
// the runtime part's (NetWasm takes Native AOT's).
public sealed class ExceptionMessagesUpstreamCompilationTests
{
    [Theory]
    [InlineData(false, WasmTarget.Wasm32)]
    [InlineData(true, WasmTarget.Wasm32)]
    [InlineData(false, WasmTarget.Wasm64)]
    [InlineData(true, WasmTarget.Wasm64)]
    public void BehavesAsDesktopDoes(bool optimize, WasmTarget target)
    {
        using var assets = TestAssets.Create();
        ICompilationScenarioExecutor executor = new CompilationScenarioExecutor(assets);
        var result = executor.Execute(new CompilationScenario(
            "ExceptionMessages", Source, "ExceptionMessages.EntryPoint", optimize, target, 41, []));

        Assert.Equal(42, result);
    }

    private const string Source = """
        using System;
        using System.Collections.Generic;
        using System.IO;
        using System.Runtime.CompilerServices;
        using System.Runtime.InteropServices;
        using System.Security;
        using System.Security.Cryptography;
        namespace ExceptionMessages;
        public static class EntryPoint
        {
            private static string Thrown(Action action)
            {
                try { action(); return "none"; }
                catch (Exception e) { return e.Message; }
            }

            private static object? s_null;
            private static int[] s_array = new int[2];
            private static int s_zero;
            private static object s_text = "x";
            private static object[] s_strings = new string[1];

            // What the runtime raises, if it is a T: its message and its HResult.
            private static string Raised<T>(Func<int> action) where T : Exception
            {
                try { return "none " + action(); }
                catch (T e) when (e.GetType() == typeof(T)) { return e.Message + "|" + e.HResult.ToString("x8"); }
                catch (Exception) { return "another type"; }
            }

            public static int Run(int input)
            {
                Exception[] defaults =
                [
                    new SystemException(),
                    new NotSupportedException(),
                    new PlatformNotSupportedException(),
                    new InvalidOperationException(),
                    new OperationCanceledException(),
                    new NullReferenceException(),
                    new IndexOutOfRangeException(),
                    new ArithmeticException(),
                    new DivideByZeroException(),
                    new OverflowException(),
                    new FormatException(),
                    new InvalidCastException(),
                    new OutOfMemoryException(),
                    new ArgumentException(),
                    new ArgumentNullException(),
                    new ArgumentOutOfRangeException(),
                    new ArrayTypeMismatchException(),
                    new AccessViolationException(),
                    new ApplicationException(),
                    new InsufficientExecutionStackException(),
                    new InsufficientMemoryException(),
                    new InvalidProgramException(),
                    new MemberAccessException(),
                    new MethodAccessException(),
                    new NotImplementedException(),
                    new RankException(),
                    new TimeoutException(),
                    new UnauthorizedAccessException(),
                    new BadImageFormatException(),
                    new DuplicateWaitObjectException(),
                    new EntryPointNotFoundException(),
                    new FieldAccessException(),
                    new DllNotFoundException(),
                    new MissingMemberException(),
                    new MissingFieldException(),
                    new MissingMethodException(),
                    new NotFiniteNumberException(),
                    new TypeLoadException(),
                    new TypeAccessException(),
                    new System.Diagnostics.UnreachableException(),
                    new KeyNotFoundException(),
                    new IOException(),
                    new EndOfStreamException(),
                    new FileNotFoundException(),
                    new FileLoadException(),
                    new DirectoryNotFoundException(),
                    new PathTooLongException(),
                    new InvalidDataException(),
                    new MarshalDirectiveException(),
                    new CryptographicException(),
                    new SecurityException(),
                    new VerificationException(),
                    new SwitchExpressionException(),
                ];
                string[] messages =
                [
                    "System error.",
                    "Specified method is not supported.",
                    "Operation is not supported on this platform.",
                    "Operation is not valid due to the current state of the object.",
                    "The operation was canceled.",
                    "Object reference not set to an instance of an object.",
                    "Index was outside the bounds of the array.",
                    "Overflow or underflow in the arithmetic operation.",
                    "Attempted to divide by zero.",
                    "Arithmetic operation resulted in an overflow.",
                    "One of the identified items was in an invalid format.",
                    "Specified cast is not valid.",
                    "Insufficient memory to continue the execution of the program.",
                    "Value does not fall within the expected range.",
                    "Value cannot be null.",
                    "Specified argument was out of the range of valid values.",
                    "Attempted to access an element as a type incompatible with the array.",
                    "Attempted to read or write protected memory. This is often an indication that other memory is corrupt.",
                    "Error in the application.",
                    "Insufficient stack to continue executing the program safely. This can happen from having too many functions on the call stack or function on the stack using too much stack space.",
                    "Insufficient memory to continue the execution of the program.",
                    "Common Language Runtime detected an invalid program.",
                    "Cannot access member.",
                    "Attempt to access the method failed.",
                    "The method or operation is not implemented.",
                    "Attempted to operate on an array with the incorrect number of dimensions.",
                    "The operation has timed out.",
                    "Attempted to perform an unauthorized operation.",
                    "Format of the executable (.exe) or library (.dll) is invalid.",
                    "Duplicate objects in argument.",
                    "Entry point was not found.",
                    "Attempted to access a field that is not accessible by the caller.",
                    "Dll was not found.",
                    "Attempted to access a missing member.",
                    "Attempted to access a non-existing field.",
                    "Attempted to access a missing method.",
                    "Number encountered was not a finite quantity.",
                    "Failure has occurred while loading a type.",
                    "Attempt to access the type failed.",
                    "The program executed an instruction that was thought to be unreachable.",
                    "The given key was not present in the dictionary.",
                    "I/O error occurred.",
                    "Attempted to read past the end of the stream.",
                    "Unable to find the specified file.",
                    "Could not load the specified file.",
                    "Unable to find the specified directory.",
                    "The specified file name or path is too long, or a component of the specified path is too long.",
                    "Found invalid data while decoding.",
                    "Marshaling directives are invalid.",
                    "Error occurred during a cryptographic operation.",
                    "Security error.",
                    "Operation could destabilize the runtime.",
                    "Non-exhaustive switch expression failed to match its input.",
                ];
                int[] results =
                [
                    unchecked((int)0x80131501),
                    unchecked((int)0x80131515),
                    unchecked((int)0x80131539),
                    unchecked((int)0x80131509),
                    unchecked((int)0x8013153b),
                    unchecked((int)0x80004003),
                    unchecked((int)0x80131508),
                    unchecked((int)0x80070216),
                    unchecked((int)0x80020012),
                    unchecked((int)0x80131516),
                    unchecked((int)0x80131537),
                    unchecked((int)0x80004002),
                    unchecked((int)0x8007000e),
                    unchecked((int)0x80070057),
                    unchecked((int)0x80004003),
                    unchecked((int)0x80131502),
                    unchecked((int)0x80131503),
                    unchecked((int)0x80004003),
                    unchecked((int)0x80131600),
                    unchecked((int)0x80131578),
                    unchecked((int)0x8013153d),
                    unchecked((int)0x8013153a),
                    unchecked((int)0x8013151a),
                    unchecked((int)0x80131510),
                    unchecked((int)0x80004001),
                    unchecked((int)0x80131517),
                    unchecked((int)0x80131505),
                    unchecked((int)0x80070005),
                    unchecked((int)0x8007000b),
                    unchecked((int)0x80131529),
                    unchecked((int)0x80131523),
                    unchecked((int)0x80131507),
                    unchecked((int)0x80131524),
                    unchecked((int)0x80131512),
                    unchecked((int)0x80131511),
                    unchecked((int)0x80131513),
                    unchecked((int)0x80131528),
                    unchecked((int)0x80131522),
                    unchecked((int)0x80131543),
                    unchecked((int)0x80131500),
                    unchecked((int)0x80131577),
                    unchecked((int)0x80131620),
                    unchecked((int)0x80070026),
                    unchecked((int)0x80070002),
                    unchecked((int)0x80131621),
                    unchecked((int)0x80070003),
                    unchecked((int)0x800700ce),
                    unchecked((int)0x80131501),
                    unchecked((int)0x80131535),
                    unchecked((int)0x80131501),
                    unchecked((int)0x8013150a),
                    unchecked((int)0x8013150d),
                    unchecked((int)0x80131509),
                ];
                for (var index = 0; index < defaults.Length; index++)
                {
                    if (defaults[index].Message != messages[index]) return 100 + index;
                    if (defaults[index].HResult != results[index]) return 200 + index;
                }
                if (new InvalidOperationException(null).Message != "Operation is not valid due to the current state of the object.") return 1;
                if (new FormatException(null, null).Message != "One of the identified items was in an invalid format.") return 2;
                if (new ArgumentNullException("p").Message != "Value cannot be null. (Parameter 'p')" ||
                    new ArgumentNullException("p", "custom").Message != "custom (Parameter 'p')") return 3;
                if (new ArgumentException("m", "p").Message != "m (Parameter 'p')" ||
                    new ArgumentException(null, "p").Message != "Value does not fall within the expected range. (Parameter 'p')" ||
                    new ArgumentException("m", "p").ParamName != "p") return 4;
                if (new ArgumentOutOfRangeException("p", 5, "m").Message != "m (Parameter 'p')\nActual value was 5." ||
                    new ArgumentOutOfRangeException("p").Message != "Specified argument was out of the range of valid values. (Parameter 'p')") return 5;
                if (Thrown(() => ArgumentOutOfRangeException.ThrowIfNegative(-3, "count")) != "count ('-3') must be a non-negative value. (Parameter 'count')\nActual value was -3.") return 6;
                if (Thrown(() => ArgumentOutOfRangeException.ThrowIfGreaterThan(9, 4, "n")) != "n ('9') must be less than or equal to '4'. (Parameter 'n')\nActual value was 9.") return 7;
                if (Thrown(() => ArgumentException.ThrowIfNullOrEmpty("", "s")) != "The value cannot be an empty string. (Parameter 's')") return 8;
                if (Thrown(() => ArgumentNullException.ThrowIfNull((object?)null, "o")) != "Value cannot be null. (Parameter 'o')") return 9;
                if (new ObjectDisposedException("Thing").Message != "Cannot access a disposed object.\nObject name: 'Thing'." ||
                    new ObjectDisposedException("Thing", "gone").Message != "gone\nObject name: 'Thing'." ||
                    new ObjectDisposedException(null).Message != "Cannot access a disposed object.") return 10;
                if (new FileNotFoundException("m", "f.txt").Message != "m" || new FileNotFoundException("m", "f.txt").FileName != "f.txt") return 11;
                if (new DirectoryNotFoundException(null).Message != "Unable to find the specified directory.") return 12;
                if (new MissingMethodException("C", "M").Message != "Method 'C.M' not found." ||
                    new MissingFieldException("C", "F").Message != "Field 'C.F' not found." ||
                    new MissingMemberException("C", "X").Message != "Member 'C.X' not found.") return 13;
                if (new TypeInitializationException("N.T", new Exception("x")).Message != "The type initializer for 'N.T' threw an exception." ||
                    new TypeInitializationException("N.T", null).TypeName != "N.T") return 14;
                if (new SwitchExpressionException(5).Message != "Non-exhaustive switch expression failed to match its input.\nUnmatched value was 5.") return 15;
                if (new NotFiniteNumberException(1.5).Message != "Overflow or underflow in the arithmetic operation." ||
                    new NotFiniteNumberException("m", 2.5).OffendingNumber != 2.5) return 16;
                if (new OperationCanceledException(new System.Threading.CancellationToken(true)).Message != "The operation was canceled." ||
                    new OperationCanceledException("m").CancellationToken.IsCancellationRequested) return 17;
                if (Raised<NullReferenceException>(() => ((string)s_null!).Length) != "Object reference not set to an instance of an object.|80004003") return 20;
                if (Raised<IndexOutOfRangeException>(() => s_array[s_array.Length + 1]) != "Index was outside the bounds of the array.|80131508") return 21;
                if (Raised<DivideByZeroException>(() => 10 / s_zero) != "Attempted to divide by zero.|80020012") return 22;
                if (Raised<OverflowException>(() => checked(int.MaxValue + s_array.Length + 1)) != "Arithmetic operation resulted in an overflow.|80131516") return 23;
                if (!Raised<InvalidCastException>(() => (int)s_text).EndsWith("|80004002", StringComparison.Ordinal)) return 24;
                if (Raised<ArrayTypeMismatchException>(() => { s_strings[0] = new object(); return 0; }) != "Attempted to access an element as a type incompatible with the array.|80131503") return 25;
                return input + 1;
            }
        }
        """;
}
