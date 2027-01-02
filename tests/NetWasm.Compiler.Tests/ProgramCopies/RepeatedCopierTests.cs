// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ProgramCopies;

namespace NetWasm.Compiler.Tests.ProgramCopies;

public sealed class RepeatedCopierTests
{
    private static readonly CopiedFile[] Files = [new("/from/nwc.exe", "nwc.exe")];

    [Fact]
    public void AFileInUseIsTriedAgain()
    {
        var copies = new Copies(new IOException("in use"), new UnauthorizedAccessException("in use"));

        Assert.Same(copies, new RepeatedCopier(copies, TimeSpan.Zero).Copy(Files, "/copies"));

        Assert.Equal(3, copies.Asked);
    }

    [Fact]
    public void AfterTheLastTimeTheErrorIsTold()
    {
        Exception[] errors = [.. Enumerable.Range(1, RepeatedCopier.Times + 1).Select(static time => time % 2 == 0 ? new UnauthorizedAccessException($"{time}") : (Exception)new IOException($"{time}"))];
        var copies = new Copies(errors);

        var thrown = Record.Exception(() => new RepeatedCopier(copies, TimeSpan.Zero).Copy(Files, "/copies"));

        Assert.Same(errors[RepeatedCopier.Times - 1], thrown);
        Assert.Equal(RepeatedCopier.Times, copies.Asked);
    }

    // It would differ the next time too.
    [Fact]
    public void ACopyThatDiffersIsNotWaitedFor()
    {
        var copies = new Copies() { Differs = true };

        Assert.Null(new RepeatedCopier(copies, TimeSpan.Zero).Copy(Files, "/copies"));

        Assert.Equal(1, copies.Asked);
    }

    [Fact]
    public void AnotherErrorIsToldAtOnce()
    {
        var copies = new Copies(new InvalidOperationException());

        Assert.Throws<InvalidOperationException>(() => new RepeatedCopier(copies, TimeSpan.Zero).Copy(Files, "/copies"));

        Assert.Equal(1, copies.Asked);
    }

    [Fact]
    public void NeedsACopier() => Assert.Throws<ArgumentNullException>("copier", () => new RepeatedCopier(null!, TimeSpan.Zero));

    private sealed class Copies(params Exception[] errors) : ICheckedCopier, IDisposable
    {
        public int Asked { get; private set; }

        public bool Differs { get; init; }

        public IDisposable? Copy(IReadOnlyList<CopiedFile> files, string folder)
        {
            Assert.Equal((Files, "/copies"), (files, folder));
            return Asked++ < errors.Length ? throw errors[Asked - 1] : Differs ? null : this;
        }

        public void Dispose()
        {
        }
    }
}
