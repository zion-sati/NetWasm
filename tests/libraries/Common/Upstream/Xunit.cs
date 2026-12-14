// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

#nullable enable

using System;
using System.Collections;
using System.Collections.Generic;

// The part of xUnit's API, besides its assertions, that dotnet/runtime's library tests use, so their files compile
// unchanged into a NetWasm TUnit suite. xUnit's runner discovers tests with reflection, so the attributes are only
// markers that tools/NetWasm.UpstreamTests reads. The assertions are xUnit's own: xunit.v3.assert.source, compiled in its
// Native AOT mode (XUNIT_AOT), which compares and formats values without reflection.
namespace Xunit
{
    [AttributeUsage(AttributeTargets.Method)]
    public class FactAttribute : Attribute
    {
        public string? Skip { get; set; }
        public int Timeout { get; set; }
        public string? DisplayName { get; set; }
    }

    [AttributeUsage(AttributeTargets.Method)]
    public class TheoryAttribute : FactAttribute
    {
    }

    [AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
    public sealed class InlineDataAttribute : Attribute
    {
        public InlineDataAttribute(params object?[]? data) { }
        public string? Skip { get; set; }
    }

    [AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
    public sealed class MemberDataAttribute : Attribute
    {
        public MemberDataAttribute(string memberName, params object?[]? parameters) { }
        public Type? MemberType { get; set; }
        public string? Skip { get; set; }
    }

    [AttributeUsage(AttributeTargets.Method)]
    public sealed class ConditionalFactAttribute : FactAttribute
    {
        public ConditionalFactAttribute(params string[] conditions) { }
        public ConditionalFactAttribute(Type calleeType, params string[] conditions) { }
    }

    [AttributeUsage(AttributeTargets.Method)]
    public sealed class ConditionalTheoryAttribute : TheoryAttribute
    {
        public ConditionalTheoryAttribute(params string[] conditions) { }
        public ConditionalTheoryAttribute(Type calleeType, params string[] conditions) { }
    }

    [AttributeUsage(AttributeTargets.All, AllowMultiple = true)]
    public sealed class ActiveIssueAttribute : Attribute
    {
        public ActiveIssueAttribute(string issue) { }
        public ActiveIssueAttribute(string issue, TestPlatforms platforms) { }
        public ActiveIssueAttribute(string issue, TestRuntimes runtimes) { }
        public ActiveIssueAttribute(string issue, TargetFrameworkMonikers frameworks) { }
    }

    [AttributeUsage(AttributeTargets.All)]
    public sealed class OuterLoopAttribute : Attribute
    {
        public OuterLoopAttribute() { }
        public OuterLoopAttribute(string reason) { }
        public OuterLoopAttribute(string reason, TestPlatforms platforms) { }
    }

    [AttributeUsage(AttributeTargets.All, AllowMultiple = true)]
    public sealed class SkipOnTargetFrameworkAttribute : Attribute
    {
        public SkipOnTargetFrameworkAttribute(TargetFrameworkMonikers frameworks, string? reason = null) { }
    }

    [AttributeUsage(AttributeTargets.All, AllowMultiple = true)]
    public sealed class SkipOnCoreClrAttribute : Attribute
    {
        public SkipOnCoreClrAttribute(string reason) { }
        public SkipOnCoreClrAttribute(string reason, RuntimeConfiguration configurations) { }
        public SkipOnCoreClrAttribute(string reason, RuntimeTestModes modes) { }
    }

    [AttributeUsage(AttributeTargets.All, AllowMultiple = true)]
    public sealed class PlatformSpecificAttribute : Attribute
    {
        public PlatformSpecificAttribute(TestPlatforms platforms) { }
    }

    [Flags]
    public enum TestPlatforms
    {
        Windows = 1, Linux = 2, OSX = 4, FreeBSD = 8, NetBSD = 16, illumos = 32, Solaris = 64, iOS = 128, tvOS = 256,
        Android = 512, Browser = 1024, MacCatalyst = 2048, LinuxBionic = 4096, Wasi = 8192, Haiku = 16384,
        AnyUnix = FreeBSD | Linux | NetBSD | OSX | illumos | Solaris | iOS | tvOS | MacCatalyst | Android | Browser | LinuxBionic | Wasi | Haiku,
        Any = ~0,
    }

    [Flags]
    public enum TargetFrameworkMonikers { Netcoreapp = 1, NetFramework = 2, Any = ~0 }

    [Flags]
    public enum TestRuntimes { CoreCLR = 1, Mono = 2, Any = ~0 }

    [Flags]
    public enum RuntimeConfiguration { Any = ~0, Checked = 1, Debug = 2, Release = 4 }

    [Flags]
    public enum RuntimeTestModes
    {
        Any = 0, RegularRun = 1, JitStress = 2, JitStressRegs = 4, JitMinOpts = 8, TailcallStress = 16, ZapDisable = 32,
        GCStress3 = 64, GCStressC = 128, AnyGCStress = GCStress3 | GCStressC,
        JitStressGroup = JitStress | JitStressRegs | JitMinOpts | TailcallStress,
    }

    public class TheoryData : IEnumerable<object?[]>
    {
        private readonly List<object?[]> _rows = new();
        protected void AddRow(params object?[] values) => _rows.Add(values);
        public IEnumerator<object?[]> GetEnumerator() => _rows.GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    public class TheoryData<T1> : TheoryData { public void Add(T1 p1) => AddRow(p1); }
    public class TheoryData<T1, T2> : TheoryData { public void Add(T1 p1, T2 p2) => AddRow(p1, p2); }
    public class TheoryData<T1, T2, T3> : TheoryData { public void Add(T1 p1, T2 p2, T3 p3) => AddRow(p1, p2, p3); }
    public class TheoryData<T1, T2, T3, T4> : TheoryData { public void Add(T1 p1, T2 p2, T3 p3, T4 p4) => AddRow(p1, p2, p3, p4); }
    public class TheoryData<T1, T2, T3, T4, T5> : TheoryData { public void Add(T1 p1, T2 p2, T3 p3, T4 p4, T5 p5) => AddRow(p1, p2, p3, p4, p5); }

    public static class Record
    {
        public static Exception? Exception(Action testCode)
        {
            try { testCode(); return null; }
            catch (Exception exception) { return exception; }
        }

        public static Exception? Exception(Func<object?> testCode)
        {
            try { testCode(); return null; }
            catch (Exception exception) { return exception; }
        }
    }
}
