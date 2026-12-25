using System.Diagnostics;

namespace DragoAnt.Build.Sdk.Tool.Tests;

/// <summary>The cleanup after a test: what another program does in the folder is not the test's failure, a handle the test leaks is.</summary>
public sealed class ScratchTests
{
    [Fact]
    public void A_folder_another_process_works_in_does_not_fail_the_cleanup()
    {
        // An editor that has the temp folder open runs git status in every new repository there.
        var scratch = new Scratch();
        var repo = scratch.Dir(Path.Combine("c", "repo"));
        File.WriteAllText(Path.Combine(repo, "a.txt"), "a");
        File.WriteAllText(Path.Combine(scratch.Dir("d"), "b.txt"), "b");
        using var other = Process.Start(new ProcessStartInfo("sort") { WorkingDirectory = repo, UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true })!;
        try
        {
            scratch.Dispose();
            Assert.False(File.Exists(Path.Combine(repo, "a.txt")));
            Assert.False(Directory.Exists(Path.Combine(scratch.Path, "d")));
        }
        finally
        {
            other.StandardInput.Close();
            other.WaitForExit();
        }
        scratch.Dispose();
        Assert.False(Directory.Exists(scratch.Path));
    }

    [Fact]
    public void A_file_the_test_left_open_fails_the_cleanup()
    {
        if (!OperatingSystem.IsWindows()) return;
        var scratch = new Scratch();
        using (File.Create(Path.Combine(scratch.Dir("c"), "open.txt")))
            Assert.ThrowsAny<IOException>(scratch.Dispose);
        scratch.Dispose();
        Assert.False(Directory.Exists(scratch.Path));
    }
}
