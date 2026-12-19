using System.IO;
using VPVIP.Services;

namespace VPVIP.Tests.Services;

public class FolderNavigationServiceTests : IDisposable
{
    private readonly string _tempDir;

    public FolderNavigationServiceTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"vpvip_nav_{Guid.NewGuid()}");
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }

    [Fact]
    public void GetAdjacentVideoFile_ReturnsNextAndPrevious_IgnoringNonVideoFiles()
    {
        var ep1 = Path.Combine(_tempDir, "ep01.mkv");
        var notes = Path.Combine(_tempDir, "ep01.srt");
        var ep2 = Path.Combine(_tempDir, "ep02.mp4");
        var readme = Path.Combine(_tempDir, "readme.txt");
        var ep3 = Path.Combine(_tempDir, "ep03.avi");

        File.WriteAllText(ep1, "");
        File.WriteAllText(notes, "");
        File.WriteAllText(ep2, "");
        File.WriteAllText(readme, "");
        File.WriteAllText(ep3, "");

        var svc = new FolderNavigationService();

        Assert.Equal(ep2, svc.GetAdjacentVideoFile(ep1, +1));
        Assert.Equal(ep3, svc.GetAdjacentVideoFile(ep2, +1));
        Assert.Null(svc.GetAdjacentVideoFile(ep3, +1));
        Assert.Equal(ep1, svc.GetAdjacentVideoFile(ep2, -1));
        Assert.Null(svc.GetAdjacentVideoFile(ep1, -1));
    }

    [Fact]
    public void GetAdjacentVideoFile_ReturnsNull_WhenDirectoryMissingOrSingleFile()
    {
        var svc = new FolderNavigationService();
        Assert.Null(svc.GetAdjacentVideoFile(Path.Combine(_tempDir, "missing.mkv"), +1));

        var only = Path.Combine(_tempDir, "only.mp4");
        File.WriteAllText(only, "");
        Assert.Null(svc.GetAdjacentVideoFile(only, +1));
        Assert.Null(svc.GetAdjacentVideoFile(only, -1));
    }
}
