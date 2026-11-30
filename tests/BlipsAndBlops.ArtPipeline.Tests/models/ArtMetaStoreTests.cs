using BlipsAndBlops.ArtPipeline.Models;

namespace BlipsAndBlops.ArtPipeline.Tests.models;

public sealed class ArtMetaStoreTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("artmeta-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private string Asset(string relativePath)
    {
        var path = Path.Combine(_root, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "art");
        return path;
    }

    [Fact]
    public void Load_IsPlaceholderWithoutASidecar() =>
        Assert.Equal(ArtStatus.Placeholder, ArtMetaStore.Load(Asset("rifle.png")));

    [Theory]
    [InlineData(ArtStatus.AiGenerated, "AiGenerated")]
    [InlineData(ArtStatus.Release, "Release")]
    public void Save_WritesAReadableSidecarThatLoadReadsBack(ArtStatus status, string name)
    {
        var rifle = Asset("rifle.png");

        ArtMetaStore.Save(rifle, status);

        Assert.Equal($"{{\n  \"status\": \"{name}\"\n}}\n", File.ReadAllText(rifle + ".artmeta").ReplaceLineEndings("\n"));
        Assert.Equal(status, ArtMetaStore.Load(rifle));
    }

    [Fact]
    public void Save_PlaceholderDeletesTheSidecarAndNeverWritesOne()
    {
        var rifle = Asset("rifle.png");
        var pistol = Asset("pistol.png");
        ArtMetaStore.Save(rifle, ArtStatus.Release);

        ArtMetaStore.Save(rifle, ArtStatus.Placeholder);
        ArtMetaStore.Save(pistol, ArtStatus.Placeholder);

        Assert.False(File.Exists(rifle + ".artmeta"));
        Assert.False(File.Exists(pistol + ".artmeta"));
        Assert.Equal(ArtStatus.Placeholder, ArtMetaStore.Load(rifle));
    }

    [Fact]
    public void Save_OnlyTouchesTheSavedAssetsOwnSidecar()
    {
        var rifle = Asset("rifle.png");
        var pistol = Asset("pistol.png");

        ArtMetaStore.Save(rifle, ArtStatus.Release);
        ArtMetaStore.Save(pistol, ArtStatus.AiGenerated);

        Assert.Equal(["pistol.png.artmeta", "rifle.png.artmeta"],
            Directory.GetFiles(_root, "*.artmeta").Select(Path.GetFileName).Order());
        Assert.Equal(ArtStatus.Release, ArtMetaStore.Load(rifle));
        Assert.Equal(ArtStatus.AiGenerated, ArtMetaStore.Load(pistol));
    }

    [Fact]
    public void SaveAll_SavesTheStatusToEveryAsset()
    {
        var rifle = Asset("rifle.png");
        var pistol = Asset("pistol.png");
        ArtMetaStore.Save(pistol, ArtStatus.AiGenerated);

        var failures = ArtMetaStore.SaveAll([rifle, pistol], ArtStatus.Release);

        Assert.Empty(failures);
        Assert.Equal(ArtStatus.Release, ArtMetaStore.Load(rifle));
        Assert.Equal(ArtStatus.Release, ArtMetaStore.Load(pistol));
    }

    [Fact]
    public void SaveAll_ReportsTheAssetsItCouldNotSaveAndSavesTheRest()
    {
        var rifle = Asset("rifle.png");
        var unreachable = Path.Combine(_root, "missing", "pistol.png");
        var shotgun = Asset("shotgun.png");

        var failures = ArtMetaStore.SaveAll([rifle, unreachable, shotgun], ArtStatus.AiGenerated);

        Assert.Equal([unreachable], failures.Select(failure => failure.AssetPath));
        Assert.NotEmpty(failures[0].Message);
        Assert.Equal(ArtStatus.AiGenerated, ArtMetaStore.Load(rifle));
        Assert.Equal(ArtStatus.AiGenerated, ArtMetaStore.Load(shotgun));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("{ \"status\": \"Finished\" }")]
    [InlineData("{ \"status\": 2 }")]
    [InlineData("[\"Release\"]")]
    public void Load_IsPlaceholderForAnUnreadableSidecar(string content)
    {
        var rifle = Asset("rifle.png");
        File.WriteAllText(rifle + ".artmeta", content);

        Assert.Equal(ArtStatus.Placeholder, ArtMetaStore.Load(rifle));
    }

    [Fact]
    public void Move_TakesTheSidecarAlongAndReplacesAStaleOne()
    {
        var rifle = Asset("rifle.png");
        var renamed = Asset("weapons/long_rifle.png");
        ArtMetaStore.Save(rifle, ArtStatus.Release);
        ArtMetaStore.Save(renamed, ArtStatus.AiGenerated);

        ArtMetaStore.Move(rifle, renamed);

        Assert.False(File.Exists(rifle + ".artmeta"));
        Assert.Equal(ArtStatus.Release, ArtMetaStore.Load(renamed));
    }

    [Fact]
    public void Move_DoesNothingWithoutASidecar()
    {
        var rifle = Asset("rifle.png");
        var renamed = Asset("long_rifle.png");
        ArtMetaStore.Save(renamed, ArtStatus.AiGenerated);

        ArtMetaStore.Move(rifle, renamed);

        Assert.Equal(ArtStatus.AiGenerated, ArtMetaStore.Load(renamed));
    }

    [Fact]
    public void MoveFolder_TakesLeftoverSidecarsToTheirMovedAssets()
    {
        var rifle = Asset("old/weapons/rifle.png");
        var lost = Asset("old/lost.png");
        ArtMetaStore.Save(rifle, ArtStatus.Release);
        ArtMetaStore.Save(lost, ArtStatus.Release);
        var movedRifle = Asset("new/weapons/rifle.png");
        File.Delete(rifle);

        ArtMetaStore.MoveFolder(Path.Combine(_root, "old"), Path.Combine(_root, "new"));

        Assert.Equal(ArtStatus.Release, ArtMetaStore.Load(movedRifle));
        Assert.False(File.Exists(rifle + ".artmeta"));
        Assert.True(File.Exists(lost + ".artmeta"));
    }

    [Fact]
    public void MoveFolder_DoesNothingWhenTheOldFolderIsGone() =>
        ArtMetaStore.MoveFolder(Path.Combine(_root, "missing"), Path.Combine(_root, "new"));

    [Fact]
    public void Remove_DeletesTheSidecarAndToleratesItsAbsence()
    {
        var rifle = Asset("rifle.png");
        ArtMetaStore.Save(rifle, ArtStatus.Release);

        ArtMetaStore.Remove(rifle);
        ArtMetaStore.Remove(rifle);

        Assert.False(File.Exists(rifle + ".artmeta"));
    }
}
