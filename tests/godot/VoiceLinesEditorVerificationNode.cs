#if TOOLS
#nullable enable
using System;
using System.IO;
using System.Linq;
using Godot;
using InteractiveFiction.Voice.Nodes;

/// <summary>
/// Opt-in check of the Voice Lines plugin; open only voice-lines-editor-verification.tscn with --editor. It points the
/// plugin at the canonical campaign and bark test story, verifies saved-setting migration, and exports to
/// <c>/tmp/voice-lines-verification/</c>, checks what was written, saves a capture of each tab, and puts the settings
/// back.
/// </summary>
[Tool]
public partial class VoiceLinesEditorVerificationNode : Node
{
    private const string Folder = "/tmp/voice-lines-verification";
    private const string Story = "res://content/stories/bark_test/story.ink";
    private const string Campaign = "res://content/stories/story/story.ink";
    private const string CampaignFolder = Folder + "/campaign";

    private int _frames;
    private string _storyRoot = "";
    private string _registry = "";
    private string[] _excluded = [];
    private string _exportFolder = "";
    private VoiceLinesScreen? _screen;

    public override void _Process(double delta)
    {
        if (!Engine.IsEditorHint())
            return;
        try
        {
            switch (++_frames)
            {
                case 120:
                    Start();
                    break;
                case 180:
                    Export(CampaignFolder);
                    break;
                case 240:
                    CheckCampaign();
                    ReloadPluginWithRoot("res://content/stories/the_cover_up/story.ink");
                    break;
                case 300:
                    CheckRoot(Campaign);
                    ReloadPluginWithRoot(Story);
                    break;
                case 360:
                    CheckRoot(Story); // A custom root survives plugin startup.
                    _screen!.EmitSignal(VoiceLinesScreen.SignalName.SettingsEdited, Story, _registry, Array.Empty<string>());
                    break;
                case 420:
                    Export(Folder);
                    break;
                case 480:
                    Check();
                    ShowTab(0);
                    break;
                case 510:
                    Capture("va-lines");
                    ShowTab(1);
                    break;
                case 540:
                    Capture("integration");
                    break;
                case 570:
                    Restore();
                    GD.Print("VOICE LINES EDITOR VERIFICATION PASSED: canonical exports, principals' lines, legacy-setting migration, custom roots and bark diagnostics.");
                    VerificationExit.Quit(this);
                    break;
            }
        }
        catch (Exception error)
        {
            GD.PushError(error.ToString());
            Restore();
            VerificationExit.Quit(this, 1);
        }
    }

    private void Start()
    {
        _storyRoot = (string)ProjectSettings.GetSetting(VoiceLinesEditorPlugin.StoryRootSetting);
        _registry = (string)ProjectSettings.GetSetting(VoiceLinesEditorPlugin.RegistrySetting);
        _excluded = (string[])ProjectSettings.GetSetting(VoiceLinesEditorPlugin.ExcludedSetting);
        _exportFolder = (string)ProjectSettings.GetSetting(VoiceLinesEditorPlugin.ExportFolderSetting);
        if (_storyRoot != Campaign || !_excluded.SequenceEqual(["barks.ink"]))
            throw new Exception($"Unexpected default settings: {_storyRoot}, [{string.Join(", ", _excluded)}].");

        EditorInterface.Singleton.SetMainScreenEditor("Voice Lines");
        _screen = EditorInterface.Singleton.GetEditorMainScreen().GetChildren().OfType<VoiceLinesScreen>().SingleOrDefault()
                  ?? throw new Exception("The Voice Lines screen is not on the editor's main screen.");
        if (Directory.Exists(Folder))
            Directory.Delete(Folder, true);
    }

    private void Export(string folder)
    {
        _screen!.EmitSignal(VoiceLinesScreen.SignalName.SheetsExportRequested, folder);
        _screen.EmitSignal(VoiceLinesScreen.SignalName.DialogueExportRequested, folder);
        _screen.EmitSignal(VoiceLinesScreen.SignalName.ReportExportRequested, folder, false);
    }

    private static void ReloadPluginWithRoot(string root)
    {
        EditorInterface.Singleton.SetPluginEnabled("voice_lines", false);
        ProjectSettings.SetSetting(VoiceLinesEditorPlugin.StoryRootSetting, root);
        if (ProjectSettings.Save() != Error.Ok)
            throw new Exception("Could not persist the story root before plugin reload.");
        EditorInterface.Singleton.SetPluginEnabled("voice_lines", true);
    }

    private void CheckRoot(string expected)
    {
        var root = (string)ProjectSettings.GetSetting(VoiceLinesEditorPlugin.StoryRootSetting);
        if (root != expected) throw new Exception($"Expected root {expected}, got {root}.");
        _screen = EditorInterface.Singleton.GetEditorMainScreen().GetChildren().OfType<VoiceLinesScreen>().Single();
        if (expected == Campaign && Godot.FileAccess.GetFileAsString("res://project.godot").Contains("res://content/stories/the_cover_up/story.ink"))
            throw new Exception("The legacy story root was not migrated on disk.");
    }

    private static void CheckCampaign()
    {
        var va = Path.Combine(CampaignFolder, VoiceLinesEditorPlugin.SheetsFolder);
        var sheets = Directory.GetFiles(va).Select(Path.GetFileName).Order().ToArray();
        if (!sheets.SequenceEqual(new[]
                { "courier.csv", "father.csv", "heiress.csv", "mechanic.csv", "shepard.csv", "treasurer.csv" }))
            throw new Exception("Unexpected campaign roles: " + string.Join(", ", sheets));
        var mechanic = File.ReadAllText(Path.Combine(va, "mechanic.csv"));
        var courier = File.ReadAllText(Path.Combine(va, "courier.csv"));
        var heiress = File.ReadAllText(Path.Combine(va, "heiress.csv"));
        if (!mechanic.Contains("thats_right,That's right.,") || !heiress.Contains("i_need_you,\"Oh, it's you. Hello.") ||
            !courier.Contains("here_for_the_job,What do you need me to do?,"))
            throw new Exception("Campaign exports miss dialogue from chapters one, two or three.");
        if (courier.Contains("hello-2,Hello.,") || mechanic.Contains("thanks-3,Thanks.,"))
            throw new Exception("The campaign sheets contain the excluded bark reference.");
        var report = File.ReadAllText(Path.Combine(CampaignFolder, VoiceLinesEditorPlugin.ReportFileName));
        foreach (var folder in new[] { "the_cover_up/", "the_promise/", "the_price/" })
            if (!report.Contains(folder)) throw new Exception("Campaign report misses " + folder);
        if (report.Contains("barks.ink:")) throw new Exception("Campaign report contains reference examples.");
        // Every principal has every bark the story asks of them, registered and recorded.
        if (report.Contains(",Missing bark,") || report.Contains(",Shared,") || report.Contains(",Missing file,"))
            throw new Exception("The campaign asks for a bark that is not registered, or not recorded:\n" + report);
        if (!report.Contains("Shepard (shepard),no_need_to_yell,OK,") ||
            !report.Contains("Father (father),faint_wheeze,OK,"))
            throw new Exception("The campaign report does not list the principals' recorded barks:\n" + report);

        var dialogue = Path.Combine(CampaignFolder, VoiceLinesEditorPlugin.DialogueFolder);
        var principals = Directory.GetFiles(dialogue).Select(Path.GetFileName).Order().ToArray();
        if (!principals.SequenceEqual(new[]
                { "courier.csv", "father.csv", "heiress.csv", "mechanic.csv", "shepard.csv", "treasurer.csv" }))
            throw new Exception("Unexpected principals' sheets: " + string.Join(", ", principals));
        var heiressLines = File.ReadAllText(Path.Combine(dialogue, "heiress.csv"));
        var courierLines = File.ReadAllText(Path.Combine(dialogue, "courier.csv"));
        var father = File.ReadAllText(Path.Combine(dialogue, "father.csv"));
        if (!heiressLines.StartsWith("\uFEFFLocation,Source,Line,Paragraph\r\n") ||
            !heiressLines.Contains("two_heiress,the_promise/heiress.ink:17,\"Oh, it's you. Hello.\",") ||
            !heiressLines.Contains("two_heiress,the_promise/heiress.ink:17,I need you to do something.,"))
            throw new Exception("The heiress's lines are not as expected:\n" + heiressLines);
        if (!courierLines.Contains("one_shepard.deliver_shepard,the_cover_up/shepard.ink:") || !father.Contains("Argghh."))
            throw new Exception("The principals' sheets miss stitch locations or the father's lines.");
        if (courierLines.Contains("barks.ink:"))
            throw new Exception("The principals' sheets contain the excluded bark reference.");
    }

    private static void Check()
    {
        var sheets = Directory.GetFiles(Path.Combine(Folder, VoiceLinesEditorPlugin.SheetsFolder))
            .Select(Path.GetFileName).Order().ToArray();
        if (!sheets.SequenceEqual(["courier.csv", "shepard.csv"]))
            throw new Exception($"Expected a sheet for the courier and Shepard, got [{string.Join(", ", sheets)}].");

        var courier = File.ReadAllText(Path.Combine(Folder, VoiceLinesEditorPlugin.SheetsFolder, "courier.csv"));
        if (!courier.StartsWith("﻿Bark Id,Line,Context\r\n") || !courier.Contains("hiyah-4,Hiyah!,"))
            throw new Exception("The courier's sheet is not as expected:\n" + courier);

        var report = File.ReadAllText(Path.Combine(Folder, VoiceLinesEditorPlugin.ReportFileName));
        foreach (var expected in new[]
                 {
                     "Shepard (shepard),mild_surprise,Missing bark,1,",
                     // The placeholder library is the reporter's only: the principals' own barks have other ids.
                     "Shepard (shepard),bye,Missing bark,",
                     "The Courier (courier),thanks-{thanks_number},Dynamic,",
                     "The Courier (courier),hiyah,Missing bark,",
                 })
            if (!report.Contains(expected))
                throw new Exception($"The report misses \"{expected}\":\n" + report);
        if (report.Contains(",Unused,"))
            throw new Exception("The report lists unused barks, though they were left out.");
        if (File.Exists(Path.Combine(Folder, ".gdignore")))
            throw new Exception("A folder outside the project got a .gdignore.");
        GD.Print(report);
    }

    private void ShowTab(int index)
    {
        var tabs = _screen!.GetChildren().OfType<TabContainer>().Single();
        tabs.CurrentTab = index;
        if (index == 0)
        {
            // Select a line, so the capture shows its context.
            var table = tabs.GetChild(0).GetChildren().OfType<VSplitContainer>().Single().GetChild<Tree>(0);
            table.GetRoot().GetChild(3).Select(0);
        }
    }

    private static void Capture(string name)
    {
        if (DisplayServer.GetName() == "headless") return;
        EditorInterface.Singleton.GetBaseControl().GetViewport().GetTexture().GetImage()
            .SavePng($"{Folder}/{name}.png");
    }

    private void Restore()
    {
        if (_exportFolder.Length > 0)
            ProjectSettings.SetSetting(VoiceLinesEditorPlugin.ExportFolderSetting, _exportFolder);
        if (_screen is not null && _registry.Length > 0)
            _screen.EmitSignal(VoiceLinesScreen.SignalName.SettingsEdited, _storyRoot, _registry, _excluded);
    }
}
#endif
