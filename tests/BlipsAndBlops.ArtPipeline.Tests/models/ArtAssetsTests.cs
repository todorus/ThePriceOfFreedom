using BlipsAndBlops.ArtPipeline.Models;

namespace BlipsAndBlops.ArtPipeline.Tests.models;

public sealed class ArtAssetsTests
{
    [Theory]
    [InlineData("res://assets/weapons/rifle.png")]
    [InlineData("res://assets/units/infantry.FBX")]
    [InlineData("res://assets/units/infantry.glb")]
    [InlineData("res://assets/audio/shot.ogg")]
    [InlineData("/home/dev/project/assets/audio/shot.WAV")]
    public void IsArtAsset_AcceptsTexturesModelsAndAudio(string path) => Assert.True(ArtAssets.IsArtAsset(path));

    [Theory]
    [InlineData("res://assets/weapons/rifle.png.artmeta")]
    [InlineData("res://assets/weapons/rifle.png.import")]
    [InlineData("res://assets/weapons/rifle.tres")]
    [InlineData("res://scenes/main.tscn")]
    [InlineData("res://src/Foo.cs")]
    [InlineData("res://assets/weapons/")]
    public void IsArtAsset_RejectsEverythingElse(string path) => Assert.False(ArtAssets.IsArtAsset(path));

    [Fact]
    public void SidecarPath_AppendsTheSidecarExtensionToTheFullFileName() =>
        Assert.Equal("res://assets/weapons/rifle.png.artmeta", ArtAssets.SidecarPath("res://assets/weapons/rifle.png"));
}
