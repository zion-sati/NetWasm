// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.Serialization;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using TUnit.Assertions;
using TUnit.Core;

namespace NetWasm.System.Text.RegularExpressions.Tests;

#pragma warning disable SYSLIB0036 // Regex.CompileToAssembly and RegexCompilationInfo are obsolete.
#pragma warning disable SYSLIB0050 // SerializationInfo and FormatterConverter are obsolete.
#pragma warning disable SYSLIB0051 // RegexParseException.GetObjectData is obsolete.
#pragma warning disable SYSLIB0052 // The Regex extensibility members are obsolete.

// The obsolete .NET surface that libraries built against .NET still bind to: RegexCompilationInfo,
// Regex.CompileToAssembly, RegexParseException.GetObjectData and the protected extensibility members. Expected values
// follow upstream's RegexCompilationInfoTests and Regex.CompileToAssembly.Tests, checked against desktop .NET 11.
public sealed class RegexLegacySurfaceTests
{
    [Test]
    public async Task CompilationInfoConstructorsStoreEveryArgument()
    {
        var withDefault = new RegexCompilationInfo("pattern", RegexOptions.Compiled, "name", "fullnamespace", true);
        var withTimeout = new RegexCompilationInfo(string.Empty, RegexOptions.None, "name", string.Empty, false, TimeSpan.FromSeconds(60));

        await Assert.That(withDefault.Pattern).IsEqualTo("pattern");
        await Assert.That(withDefault.Options).IsEqualTo(RegexOptions.Compiled);
        await Assert.That(withDefault.Name).IsEqualTo("name");
        await Assert.That(withDefault.Namespace).IsEqualTo("fullnamespace");
        await Assert.That(withDefault.IsPublic).IsTrue();
        await Assert.That(withDefault.MatchTimeout).IsEqualTo(Regex.InfiniteMatchTimeout);

        await Assert.That(withTimeout.Pattern).IsEqualTo(string.Empty);
        await Assert.That(withTimeout.Options).IsEqualTo(RegexOptions.None);
        await Assert.That(withTimeout.Namespace).IsEqualTo(string.Empty);
        await Assert.That(withTimeout.IsPublic).IsFalse();
        await Assert.That(withTimeout.MatchTimeout).IsEqualTo(TimeSpan.FromSeconds(60));
    }

    [Test]
    public async Task CompilationInfoSettersValidateLikeDotNet()
    {
        var info = new RegexCompilationInfo("pattern", RegexOptions.None, "name", "fullnamespace", true, TimeSpan.FromSeconds(60));

        info.IsPublic = false;
        info.Options = RegexOptions.Compiled | RegexOptions.CultureInvariant;
        info.Name = "Name";
        info.Namespace = string.Empty;
        info.Pattern = string.Empty;
        info.MatchTimeout = TimeSpan.FromMilliseconds(1);
        await Assert.That(info.IsPublic).IsFalse();
        await Assert.That(info.Options).IsEqualTo(RegexOptions.Compiled | RegexOptions.CultureInvariant);
        await Assert.That(info.Name).IsEqualTo("Name");
        await Assert.That(info.Namespace).IsEqualTo(string.Empty);
        await Assert.That(info.Pattern).IsEqualTo(string.Empty);
        await Assert.That(info.MatchTimeout).IsEqualTo(TimeSpan.FromMilliseconds(1));
        info.MatchTimeout = TimeSpan.FromMilliseconds(int.MaxValue - 1);
        await Assert.That(info.MatchTimeout).IsEqualTo(TimeSpan.FromMilliseconds(int.MaxValue - 1));

        await Assert.That(ParamNameOf<ArgumentNullException>(() => info.Name = null!)).IsEqualTo("Name");
        await Assert.That(ParamNameOf<ArgumentException>(() => info.Name = string.Empty)).IsEqualTo("Name");
        await Assert.That(ParamNameOf<ArgumentNullException>(() => info.Namespace = null!)).IsEqualTo("Namespace");
        await Assert.That(ParamNameOf<ArgumentNullException>(() => info.Pattern = null!)).IsEqualTo("Pattern");
        await Assert.That(ParamNameOf<ArgumentOutOfRangeException>(() => info.MatchTimeout = TimeSpan.Zero)).IsEqualTo("matchTimeout");
        await Assert.That(ParamNameOf<ArgumentOutOfRangeException>(() => info.MatchTimeout = TimeSpan.FromMilliseconds(int.MaxValue))).IsEqualTo("matchTimeout");
        await Assert.That(ParamNameOf<ArgumentOutOfRangeException>(() => info.MatchTimeout = TimeSpan.MinValue)).IsEqualTo("matchTimeout");
        await Assert.That(info.Name).IsEqualTo("Name");
    }

    [Test]
    public async Task CompileToAssemblyThrowsPlatformNotSupportedForEveryOverload()
    {
        RegexCompilationInfo[] infos = [new RegexCompilationInfo("abcd", RegexOptions.None, "abcd", "SomeNamespace", true)];
        var name = new AssemblyName("abcd");
        // CustomAttributeBuilder can't be constructed on NetWasm (no Reflection.Emit), so an empty array stands in.
        CustomAttributeBuilder[] attributes = [];

        var nullArguments = new[]
        {
            Catch(() => Regex.CompileToAssembly(null!, null!)),
            Catch(() => Regex.CompileToAssembly(null!, null!, null)),
            Catch(() => Regex.CompileToAssembly(null!, null!, null, null)),
        };
        var realArguments = new[]
        {
            Catch(() => Regex.CompileToAssembly(infos, name)),
            Catch(() => Regex.CompileToAssembly(infos, name, attributes)),
            Catch(() => Regex.CompileToAssembly(infos, name, attributes, "resourceFile")),
        };

        foreach (var exception in nullArguments)
        {
            await Assert.That(exception is PlatformNotSupportedException).IsTrue();
        }

        foreach (var exception in realArguments)
        {
            await Assert.That(exception is PlatformNotSupportedException).IsTrue();
#if NETWASM
            // NetWasm sets UseSystemResourceKeys, so the message is the resource key.
            await Assert.That(exception!.Message).IsEqualTo("PlatformNotSupported_CompileToAssembly");
#else
            await Assert.That(exception!.Message).IsEqualTo(
                "This platform does not support writing compiled regular expressions to an assembly. Use GeneratedRegexAttribute with the regular expression source generator instead.");
#endif
        }
    }

    [Test]
    public async Task ParseExceptionGetObjectDataFollowsThePlatformFormatterContract()
    {
        RegexParseException? parseError = null;
        try
        {
            _ = new Regex("a(");
        }
        catch (RegexParseException exception)
        {
            parseError = exception;
        }

        await Assert.That(parseError).IsNotNull();
#if NETWASM
        // Formatter serialization is unavailable on NetWasm: SerializationInfo can't be constructed, and the override
        // reaches ArgumentException's GetObjectData, which throws.
        await Assert.That(Catch(() => _ = new SerializationInfo(typeof(RegexParseException), new FormatterConverter())) is PlatformNotSupportedException).IsTrue();
        await Assert.That(Catch(() => parseError!.GetObjectData(null!, default)) is PlatformNotSupportedException).IsTrue();
#else
        var info = new SerializationInfo(typeof(RegexParseException), new FormatterConverter());
        Exception? failure = Catch(() => parseError!.GetObjectData(info, default));
        // .NET serializes the exception as an ArgumentException, for .NET Framework compatibility.
        await Assert.That(failure).IsNull();
        await Assert.That(info.FullTypeName).IsEqualTo("System.ArgumentException");
#endif
    }

    [Test]
    public async Task ExtensibilityMembersStayCallableFromDerivedTypes()
    {
        var compiled = new DerivedRegex("a", RegexOptions.Compiled);
        var rightToLeft = new DerivedRegex("a", RegexOptions.RightToLeft);

        compiled.CallInitializeReferences();
        compiled.CallInitializeReferences();
        await Assert.That(compiled.CallUseOptionC()).IsTrue();
        await Assert.That(compiled.CallUseOptionR()).IsFalse();
        await Assert.That(rightToLeft.CallUseOptionC()).IsFalse();
        await Assert.That(rightToLeft.CallUseOptionR()).IsTrue();
        await Assert.That(compiled.IsMatch("bab")).IsTrue();
    }

    [Test]
    public async Task GroupCollectionTryGetValueReturnsNullForMissingNames()
    {
        GroupCollection groups = Regex.Match("2026-12", @"(?<year>\d{4})-(?<month>\d{2})").Groups;

        bool found = groups.TryGetValue("year", out Group? year);
        await Assert.That(found).IsTrue();
        await Assert.That(year!.Value).IsEqualTo("2026");

        bool missing = groups.TryGetValue("day", out Group? day);
        await Assert.That(missing).IsFalse();
        await Assert.That(day).IsNull();
    }

    private static Exception? Catch(Action operation)
    {
        try
        {
            operation();
            return null;
        }
        catch (Exception exception)
        {
            return exception;
        }
    }

    private static string? ParamNameOf<T>(Action operation)
        where T : ArgumentException
    {
        Exception? exception = Catch(operation);
        return exception?.GetType() == typeof(T) ? ((T)exception).ParamName : $"<{exception?.GetType().Name ?? "no exception"}>";
    }

    private sealed class DerivedRegex : Regex
    {
        public DerivedRegex(string pattern, RegexOptions options)
            : base(pattern, options)
        {
        }

        public void CallInitializeReferences() => InitializeReferences();

        public bool CallUseOptionC() => UseOptionC();

        public bool CallUseOptionR() => UseOptionR();
    }
}
