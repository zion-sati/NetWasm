// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.FastEdits.Hosting;

namespace NetWasm.FastEdits.Tests.Hosting;

/// <summary>The program in this process, where many threads write to both streams at once.</summary>
[Collection(Name)]
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class ProgramConsoleTests : IDisposable
{
    // The program takes the console of the whole process and closes it at its end. Code of another test that prints would fail.
    private const string Name = "The console of the process";

    private static readonly TimeSpan Limit = TimeSpan.FromMinutes(2);

    private readonly TestFolder _folder = new();
    private readonly string _edits;

    public ProgramConsoleTests()
    {
        // No build has left anything there, which the program tells the server.
        _edits = Directory.CreateDirectory(Path.Combine(_folder.Root, "edits")).FullName;
    }

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task EndsWithItsInput()
    {
        var (input, output, error) = (Console.In, Console.Out, Console.Error);
        try
        {
            using var said = new Talking("load\n"u8.ToArray());
            using var heard = new MemoryStream();

            var ended = new List<int>();
            Assert.Equal(0, await Program.MainAsync([_edits], said, heard, ended.Add).WaitAsync(Limit, TestContext.Current.CancellationToken));
            Assert.Equal([0], ended);

            var lines = File.ReadAllLines(Path.Combine(_edits, LogWriter.FileName));
            Assert.All(lines, static line => Assert.Contains(line, (string[])[Talking.Said, Talking.SaidToError]));
            Assert.Equal((4 * Talking.Lines, 4 * Talking.Lines), (lines.Count(static line => line == Talking.Said), lines.Count(static line => line == Talking.SaidToError)));
        }
        finally
        {
            Console.SetIn(input);
            Console.SetOut(output);
            Console.SetError(error);
        }
    }

    // As generators, analyzers and tasks may.
    private sealed class Talking(byte[] bytes) : MemoryStream(bytes)
    {
        public const int Lines = 500;
        public static readonly string Said = new('o', 60), SaidToError = new('e', 90);
        private bool _hasTalked;

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (!_hasTalked) Parallel.For(0, 8, new() { MaxDegreeOfParallelism = 8 }, static thread =>
            {
                for (var i = 0; i < Lines; i++) (thread % 2 == 0 ? Console.Out : Console.Error).WriteLine(thread % 2 == 0 ? Said : SaidToError);
            });
            _hasTalked = true;
            return base.ReadAsync(buffer, cancellationToken);
        }
    }
}
