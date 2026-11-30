#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BlipsAndBlops.EventBus.Model;
using BlipsAndBlops.EventBus.Nodes;
using BlipsAndBlops.Scenes.Events;
using BlipsAndBlops.Scenes.Nodes;
using Godot;
using InteractiveFiction.Credits.Authoring;
using InteractiveFiction.Credits.Events;
using InteractiveFiction.Credits.Nodes;
using InteractiveFiction.Dialog.Nodes;
using InteractiveFiction.Music.Events;
using InteractiveFiction.Music.Models;
using InteractiveFiction.Music.Nodes;
using InteractiveFiction.Story.Events;
using InteractiveFiction.Story.Nodes;

/// <summary>
/// Plays <c>credits_story.ink.json</c> on the real city map, through the main scene, to its end: the dialog ends on
/// The End, a button, and pressing it fades in the credits over the map. They show credits of the verification's own (a
/// fixture built here, with images, audio clips and a track, and short timings): the title and the line under it,
/// centred, held, then a full page per person in turn, its text and image swapping sides each time, each held until its
/// clips have played one after another, or for the least hold if that is longer. The credits' track crossfades in on
/// the music's background channel. Then they fade out and ask for the start menu, once, whose theme crossfades back. A
/// second story then ends the same way, and Accept cuts it short. Last, the start menu's Credits button opens them in a
/// scene of their own, and they go back to the menu. Given <c>-- --deferred</c>, every connection of the credits
/// screen and of the dialog's column and presenter is deferred. With a display, it saves the screens as PNGs in
/// <c>CREDITS_CAPTURE_DIR</c> (default <c>/tmp</c>). See <c>src/credits/docs/credits.md</c>.
/// </summary>
public partial class CreditsVerificationNode : Node
{
    private const string StoryFile = "res://tests/godot/credits_story.ink.json";
    private const string CityMap = "res://scenes/city_map.tscn";
    private const string StartMenu = "res://scenes/start_menu.tscn";
    private const float TitleHold = 0.5f;
    private const float Transition = 0.3f;
    private const float CreditHold = 0.6f;
    private const string CreditsScene = "res://scenes/credits/credits.tscn";

    private readonly List<(IDomainEvent Event, ulong At)> _events = [];
    private readonly Fixture _fixture = new();
    private readonly List<(AudioStream Clip, ulong At)> _heard = [];
    private readonly List<(int Credit, int Pair, ulong At)> _pairs = [];

    /// <summary>The verification's own credits: four entries, one without a name, with pairs of images and clips, and a track.</summary>
    private sealed class Fixture
    {
        public readonly AudioStreamWav Long = Silence(1.2f);
        public readonly AudioStreamWav First = Silence(0.4f);
        public readonly AudioStreamWav Second = Silence(0.5f);
        public readonly AudioStreamWav Music = Silence(1f, loop: true);
        public readonly Texture2D Red = Picture(new Color(1, 0, 0));
        public readonly Texture2D Green = Picture(new Color(0, 1, 0));
        public readonly CreditsResource Credits;

        /// <summary>The people shown, in order, with their pairs.</summary>
        public readonly (string Role, string Name, Pair[] Pairs)[] People;

        /// <summary>One pair: its image and sound, the least time it shows, and the pause after it.</summary>
        public sealed record Pair(Texture2D? Image, AudioStream? Sound, float Minimum, float Delay)
        {
            /// <summary>How long the pair takes: the longer of its sound and its minimum, then its delay.</summary>
            public double Seconds => Math.Max(Sound?.GetLength() ?? 0, Minimum) + Delay;
        }

        public Fixture()
        {
            People =
            [
                // A minimum shorter than the clip, which must not cut it short; then an image without sound.
                ("Writing", "Ada", [new Pair(Red, Long, 0.3f, 0.3f), new Pair(Green, null, 0.6f, 0.3f)]),
                ("", "Grace", []),
                // A clip without an image, under a minimum longer than the clip; then both.
                ("Music", "Hedy", [new Pair(null, First, 0.8f, 0.2f), new Pair(Green, Second, 0.3f, 0.2f)]),
            ];
            Credits = new CreditsResource
            {
                Title = "Fixture Runner",
                Subtitle = "a fixture by",
                Music = Music,
                People = new Godot.Collections.Array<CreditResource>
                {
                    Credit(People[0]),
                    new() { Role = "Art", Name = " " },
                    Credit(People[1]),
                    Credit(People[2]),
                },
            };
        }

        private static CreditResource Credit((string Role, string Name, Pair[] Pairs) person) => new()
        {
            Role = person.Role,
            Name = person.Name,
            Pairs = new Godot.Collections.Array<CreditPairResource>(person.Pairs.Select(pair => new CreditPairResource
            {
                Image = pair.Image,
                Sound = pair.Sound,
                MinimumSeconds = pair.Minimum,
                Delay = pair.Delay,
            })),
        };

        private static AudioStreamWav Silence(float seconds, bool loop = false)
        {
            var frames = (int)(22050 * seconds);
            return new AudioStreamWav
            {
                Format = AudioStreamWav.FormatEnum.Format16Bits,
                MixRate = 22050,
                Stereo = false,
                Data = new byte[frames * 2],
                LoopMode = loop ? AudioStreamWav.LoopModeEnum.Forward : AudioStreamWav.LoopModeEnum.Disabled,
                LoopEnd = loop ? frames : 0,
            };
        }

        private static Texture2D Picture(Color color)
        {
            var image = Image.CreateEmpty(64, 32, false, Image.Format.Rgba8);
            image.Fill(color);
            return ImageTexture.CreateFromImage(image);
        }
    }

    /// <summary>Gives the credits screens of a scene coming in the fixture and its short timings, and hears their voice.</summary>
    private void UseFixture(Node root)
    {
        foreach (var screen in Descendants(root).OfType<CreditsScreenNode>())
        {
            screen.Credits = _fixture.Credits;
            var roll = Descendants(screen).OfType<CreditsRollNode>().Single();
            roll.TitleHoldSeconds = TitleHold;
            roll.TransitionSeconds = Transition;
            roll.CreditHoldSeconds = CreditHold;
            roll.PairStarted += (credit, pair) => _pairs.Add((credit, pair, Time.GetTicksMsec()));
            // Each clip as it starts: the voice moves on to the next clip before anyone else hears that one finish.
            var voice = Descendants(screen).OfType<CreditVoiceNode>().Single();
            AudioStream? playing = null;
            void Sample()
            {
                if (!IsInstanceValid(voice))
                {
                    GetTree().ProcessFrame -= Sample;
                    return;
                }
                var now = voice.Playing ? voice.Stream : null;
                if (now is not null && !ReferenceEquals(now, playing))
                    _heard.Add((now, Time.GetTicksMsec()));
                playing = now;
            }
            GetTree().ProcessFrame += Sample;
        }
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    public override async void _Ready()
    {
        try
        {
            var deferred = OS.GetCmdlineUserArgs().Contains("--deferred");
            await Verify(deferred);
            GD.Print($"CREDITS VERIFICATION PASSED ({(deferred ? "deferred" : "direct")} connections): the story ended on The End; pressing it faded the credits in with the title and their own track, held the title, then showed a full page per person, text and images swapping sides, each playing its pairs in turn (an image fading or crossfading in, a clip, held for the longer of the clip and the pair's minimum, then its delay) with its images moving off with it, a page without pairs held for the credit hold, faded them out and asked for the start menu once, whose theme came back; Accept cut a second run short and silenced the voice; the start menu's Credits button opened them and they went back to the menu.");
            VerificationExit.Quit(this);
        }
        catch (Exception error)
        {
            GD.PushError(error.ToString());
            GD.PrintErr("Events: " + string.Join(", ", _events.Select(e => e.Event.GetType().Name)));
            VerificationExit.Quit(this, 1);
        }
    }

    private async Task Verify(bool deferred)
    {
        var pass = deferred ? "deferred" : "direct";
        var main = VerificationScene.Load("res://scenes/main.tscn").Instantiate();
        var bus = main.GetNode<EventBusNode>("EventBus");
        var switcher = main.GetNode<SceneSwitcherNode>("SceneSwitcher");
        bus.DomainEvent += dto => _events.Add((dto.Value, Time.GetTicksMsec()));
        switcher.SceneLoaded += root =>
        {
            foreach (var story in Descendants(root).OfType<StoryNode>())
                story.PlaysImportedStory = true;
            UseFixture(root);
            if (!deferred || (root.SceneFilePath != CityMap && root.SceneFilePath != CreditsScene))
                return;
            foreach (var screen in Descendants(root).OfType<CreditsScreenNode>())
                Defer(screen);
            foreach (var column in Descendants(root).OfType<DialogColumnNode>())
                Defer(column, recurse: false);
            foreach (var presenter in Descendants(root).OfType<DialogNode>())
                Defer(presenter, recurse: false);
        };
        AddChild(main);

        await Until(() => Last<SceneChangedEvent>(e => e.ScenePath == StartMenu), "the start menu");
        await RollToTheEnd(main, bus, pass);
        await SkipTheRoll(main, bus, pass);
        await FromTheStartMenu(main, pass);
    }

    /// <summary>The start menu's Credits button opens the credits in a scene of their own, which go back to the menu.</summary>
    private async Task FromTheStartMenu(Node main, string pass)
    {
        var button = Descendants(main).OfType<Button>().Single(b => b.Name == "Credits" && b.Text == "Credits");
        Check(!button.Disabled, "The start menu's Credits button is disabled.");
        Capture($"credits-start-menu-{pass}");

        // A real press: the menu's buttons act in BaseButton._Pressed, which an emitted signal does not reach.
        var before = _events.Count;
        button.GrabFocus();
        await Frames(1);
        Accept();
        await Until(() => After<SceneChangedEvent>(before, e => e.ScenePath == CreditsScene), "the credits scene", 10);
        await Until(() => After<CreditsShownEvent>(before), "the credits shown from the start menu");
        var screen = Descendants(main).OfType<CreditsScreenNode>().Single();
        Check(screen.Visible, "The credits from the start menu are not shown.");

        await Seconds(3.1);
        var title = screen.GetNode<Label>("Roll/Header/Title");
        Check(screen.Modulate.A > 0.99f && title.Text == _fixture.Credits.Title && title.Modulate.A > 0.99f,
            $"The credits from the start menu show \"{title.Text}\" at alpha {screen.Modulate.A} / {title.Modulate.A}.");
        Capture($"credits-from-menu-{pass}");

        await Seconds(1.5);
        Accept();
        var ended = await Until(() => After<CreditsEndedEvent>(before), "the end of the credits from the start menu", 10);
        Check(ended.Skipped, "The credits from the start menu did not end as skipped.");
        await Until(() => _events.Skip(Index(ended)).Select(e => e.Event).OfType<SceneChangedEvent>().FirstOrDefault(e => e.ScenePath == StartMenu), "the start menu after the credits", 10);
        var requests = _events.Skip(before).Select(e => e.Event).OfType<SceneChangeRequestedEvent>().ToList();
        Check(requests.Count == 2 && requests[0].ScenePath == CreditsScene && requests[1].ScenePath == StartMenu,
            $"Going to the credits and back asked for {string.Join(", ", requests.Select(r => r.ScenePath))}.");
    }

    /// <summary>The first story: the credits roll all the way, then the game goes back to the start menu.</summary>
    private async Task RollToTheEnd(Node main, EventBusNode bus, string pass)
    {
        var (screen, end) = await PlayToTheEnd(main, bus, $"{pass}-roll");
        Check(!screen.Visible, "The credits show before The End is pressed.");
        Capture($"credits-the-end-{pass}");

        var before = _events.Count;
        end.EmitSignal(BaseButton.SignalName.Pressed);
        end.EmitSignal(BaseButton.SignalName.Pressed);
        await Until(() => After<CreditsShownEvent>(before), "the credits shown");
        await Frames(2);
        Check(screen.Visible, "The credits are not shown once The End is pressed.");
        Check(end.Disabled, "The End can still be pressed once pressed.");
        Check(main.GetViewport().GuiGetFocusOwner() is null, "The End keeps the focus behind the credits.");

        await Seconds(0.5);
        Check(screen.Modulate.A is > 0.05f and < 0.95f, $"The credits are not fading in half a second in: alpha {screen.Modulate.A}.");
        await Seconds(2.6);
        Check(screen.Modulate.A > 0.99f, $"The credits have not faded in by 3.1 s: alpha {screen.Modulate.A}.");

        // The heading, centred, with the pages waiting below the screen.
        var roll = Descendants(screen).OfType<CreditsRollNode>().Single();
        var title = screen.GetNode<Label>("Roll/Header/Title");
        var subtitle = screen.GetNode<Label>("Roll/Header/Subtitle");
        var header = screen.GetNode<Control>("Roll/Header");
        var people = Descendants(screen).OfType<CreditsListNode>().Single();
        var page = roll.Size.Y;
        Check(title.Text == _fixture.Credits.Title && subtitle.Text == _fixture.Credits.Subtitle,
            $"The credits are headed \"{title.Text}\" / \"{subtitle.Text}\", not \"{_fixture.Credits.Title}\" / \"{_fixture.Credits.Subtitle}\".");
        Check(title.Modulate.A > 0.99f && subtitle.Modulate.A > 0.99f,
            $"The heading has not faded in by 3.1 s: {title.Modulate.A}, {subtitle.Modulate.A}.");
        Check(Font(title).EndsWith("Blinker-SemiBold.ttf") && title.GetThemeFontSize("font_size") > subtitle.GetThemeFontSize("font_size"),
            $"The title is {Font(title)} at {title.GetThemeFontSize("font_size")}, the subtitle at {subtitle.GetThemeFontSize("font_size")}.");
        var centre = (page - header.Size.Y) / 2f;
        Check(Math.Abs(header.Position.Y - centre) < 1f, $"The heading is at {header.Position.Y}, not centred at {centre}.");
        Check(Math.Abs(people.Position.Y - page) < 1f, $"The pages are at {people.Position.Y}, not waiting a page ({page}) below.");
        CheckPages(people, roll);
        Capture($"credits-title-{pass}");

        // The credits' track crossfades in on the background channel.
        var music = await Until(() => After<MusicChangedEvent>(before, e => e.Channel == MusicChannels.Background && e.Clip == CreditsScreenNode.MusicClip), "the credits' track");
        var autoload = GetTree().Root.GetNode<MusicNode>("Music");
        Check(autoload.GetChildren().OfType<AudioStreamPlayer>().Any(p => ReferenceEquals(p.Stream, _fixture.Music) && p.Playing),
            "The credits' track does not play in the Music autoload.");
        Check(music.Previous is not null, "The credits' track faded in from silence, not from the map's theme.");

        // The title holds, centred, after the fade-in, then each page comes into place in turn and plays its pairs.
        var opened = _events.Skip(before).First(e => e.Event is CreditsShownEvent).At;
        var pages = people.GetChildren().OfType<CreditEntryNode>().ToList();
        var pictures = pages.Select(page => page.GetNode<CreditImageNode>("Image/Picture")).ToList();
        var frames = pages.Select(page => page.GetNode<Control>("Image")).ToList();
        var shown = new List<(CreditShownEvent Event, ulong At)>();
        async Task<CreditShownEvent> Shown(int position) =>
            await Until(() => After<CreditShownEvent>(before, e => e.Position == position), $"credit {position}", 20);
        async Task<ulong> PairStart(int credit, int pair)
        {
            var deadline = Time.GetTicksMsec() + 20_000;
            while (true)
            {
                foreach (var started in _pairs)
                    if (started.At >= opened && started.Credit == credit && started.Pair == pair)
                        return started.At;
                if (Time.GetTicksMsec() > deadline)
                    throw new Exception($"Timed out waiting for pair {pair + 1} of credit {credit + 1}.");
                await Frames(1);
            }
        }

        // Ada: her page arrives blank, her red image fades in with her clip, then crossfades to green.
        var ada = await Shown(1);
        shown.Add((ada, At(ada)));
        Check(shown[0].At - opened >= (ulong)((4.0 + TitleHold + Transition) * 1000) - 100,
            $"The first credit came {shown[0].At - opened} ms after the credits opened, before the title had held.");
        await Seconds(0.1);
        Check(Math.Abs(people.Position.Y) < 1f && header.Position.Y + header.Size.Y < 0f,
            $"The first page is at {people.Position.Y}, the heading at {header.Position.Y}: not moved up a page.");
        Check(ReferenceEquals(pictures[0].Current, _fixture.Red) && pictures[0].Faded is > 0f and < 1f,
            $"Ada's first image is not fading in as her page arrives ({pictures[0].Faded:0.00}).");
        Capture($"credits-page-{pass}");
        var adaSecond = await PairStart(0, 1);
        Check((adaSecond - shown[0].At) / 1000.0 >= _fixture.People[0].Pairs[0].Seconds - 0.1,
            $"Ada's second pair started {(adaSecond - shown[0].At) / 1000.0:0.00} s into her page, before her 1.2 s clip and its delay, though its minimum is shorter.");
        await Seconds(0.1);
        Check(ReferenceEquals(pictures[0].Current, _fixture.Green) && pictures[0].Faded is > 0f and < 1f,
            $"Ada's images do not crossfade from red to green ({pictures[0].Faded:0.00}).");

        // Grace, without pairs, holds for the credit hold; Ada's image moves off with her page, still showing.
        var grace = await Shown(2);
        shown.Add((grace, At(grace)));
        Check(ReferenceEquals(pictures[0].Current, _fixture.Green) && pictures[0].Faded >= 1f && frames[0].Visible,
            $"Ada's image faded out, or changed, as her page moved off ({pictures[0].Faded:0.00}).");
        var adaHeld = (shown[1].At - shown[0].At) / 1000.0;
        var adaTakes = _fixture.People[0].Pairs.Sum(pair => pair.Seconds) + Transition;
        Check(adaHeld >= adaTakes - 0.1, $"Ada's page moved on after {adaHeld:0.00} s, before her pairs and their delays ({adaTakes:0.00} s).");

        // Hedy: her first pair has a clip but no image, so her page stays blank; then green fades in.
        var hedy = await Shown(3);
        shown.Add((hedy, At(hedy)));
        var graceHeld = (shown[2].At - shown[1].At) / 1000.0;
        Check(graceHeld >= CreditHold + Transition - 0.1 && graceHeld < adaHeld - 0.5,
            $"Grace's page, without pairs, held {graceHeld:0.00} s (Ada's {adaHeld:0.00} s).");
        await Seconds(0.1);
        Check(pictures[2].Current is null && frames[2].Visible, "Hedy's first pair, without an image, shows one.");
        var hedySecond = await PairStart(2, 1);
        Check((hedySecond - shown[2].At) / 1000.0 >= _fixture.People[2].Pairs[0].Seconds - 0.1,
            $"Hedy's second pair started {(hedySecond - shown[2].At) / 1000.0:0.00} s into her page, before her first pair's minimum, which is longer than its clip, and its delay.");
        await Seconds(0.1);
        Check(ReferenceEquals(pictures[2].Current, _fixture.Green), "Hedy's second pair does not show its image.");

        Check(shown.Select(e => e.Event).SequenceEqual(_fixture.People.Select((person, index) => new CreditShownEvent(index + 1, person.Name))),
            $"The credits showed {string.Join(", ", shown.Select(e => e.Event))}.");
        var started = _pairs.Where(e => e.At >= opened).Select(e => (e.Credit, e.Pair)).ToList();
        Check(started.SequenceEqual([(0, 0), (0, 1), (2, 0), (2, 1)]),
            $"The pairs started in the order {string.Join(", ", started)}.");

        var ended = await Until(() => Last<CreditsEndedEvent>(), "the credits' end", 30);
        Check(!ended.Skipped, "The credits that showed every page ended as skipped.");
        var hedyHeld = (At(ended) - shown[2].At) / 1000.0;
        var hedyTakes = _fixture.People[2].Pairs.Sum(pair => pair.Seconds) + 1.0;
        Check(hedyHeld >= hedyTakes - 0.1,
            $"The credits closed {hedyHeld:0.00} s after Hedy's page, before her pairs, their delays and the fade-out ({hedyTakes:0.00} s).");
        var heard = _heard.Where(e => e.At >= shown[0].At).Select(e => e.Clip).ToList();
        Check(heard.Count == 3 && ReferenceEquals(heard[0], _fixture.Long) && ReferenceEquals(heard[1], _fixture.First) && ReferenceEquals(heard[2], _fixture.Second),
            $"The voice played {heard.Count} clips, not Ada's, then Hedy's two in order, each once.");
        var leaving = await Until(() => _events.Skip(Index(ended)).Select(e => e.Event).OfType<SceneChangeRequestedEvent>().FirstOrDefault(), "the request for the start menu");
        Check(leaving.ScenePath == StartMenu, $"The credits asked for {leaving.ScenePath}.");
        await Until(() => _events.Skip(Index(leaving)).Select(e => e.Event).OfType<SceneChangedEvent>().FirstOrDefault(e => e.ScenePath == StartMenu), "the start menu again", 10);
        await Until(() => After<MusicChangedEvent>(Index(leaving), e => e.Channel == MusicChannels.Background && e.Clip == "menu" && e.Previous == CreditsScreenNode.MusicClip),
            "the start menu's theme after the credits'");
        Check(_events.Skip(before).Count(e => e.Event is CreditsShownEvent) == 1, "The credits opened more than once.");
        Check(_events.Skip(before).Count(e => e.Event is SceneChangeRequestedEvent) == 1, "The credits asked for a scene more than once.");
    }

    /// <summary>Each person has a page as large as the roll, with their text and image, the sides swapping each time.</summary>
    private void CheckPages(CreditsListNode people, CreditsRollNode roll)
    {
        var pages = people.GetChildren().OfType<CreditEntryNode>().ToList();
        Check(pages.Count == _fixture.People.Length, $"The credits show {pages.Count} pages, not {_fixture.People.Length}: the entry without a name is not left out.");
        foreach (var (entry, index) in pages.Select((entry, index) => (entry, index)))
        {
            var (roleText, nameText, pairs) = _fixture.People[index];
            Check(Math.Abs(entry.Size.Y - roll.Size.Y) < 1f && Math.Abs(entry.Size.X - roll.Size.X) < 1f,
                $"{nameText}'s page is {entry.Size}, not the roll's {roll.Size}.");
            var role = entry.GetNode<Label>("Text/Role");
            var name = entry.GetNode<Label>("Text/Name");
            var text = entry.GetNode<Control>("Text");
            var picture = entry.GetNode<CreditImageNode>("Image/Picture");
            var frame = entry.GetNode<Control>("Image");
            Check(role.Text == roleText && name.Text == nameText && role.Visible == (roleText.Length > 0),
                $"Page {index + 1} reads \"{role.Text}\" ({(role.Visible ? "shown" : "hidden")}) / \"{name.Text}\", not \"{roleText}\" / \"{nameText}\".");
            Check(Font(role).EndsWith("Blinker-Bold.ttf") && Font(name).EndsWith("Blinker-Regular.ttf"),
                $"The role is in {Font(role)} and the name in {Font(name)}.");
            // Before its pairs play, a page shows no image; its image half shows only if a pair has an image.
            var hasImage = pairs.Any(pair => pair.Image is not null);
            Check(picture.Current is null && frame.Visible == hasImage,
                $"{nameText}'s page shows an image before its pairs play, or {(frame.Visible ? "shows" : "hides")} its image half.");
            var textLeft = text.Position.X + text.Size.X / 2f < entry.Size.X / 2f;
            var imageLeft = frame.Position.X + frame.Size.X / 2f < entry.Size.X / 2f;
            Check(textLeft == (index % 2 == 0) && imageLeft != textLeft,
                $"{nameText}'s page has its text on the {(textLeft ? "left" : "right")} and its image on the {(imageLeft ? "left" : "right")}.");
        }
    }

    /// <summary>The second story: Accept while the credits roll goes straight to the fade-out.</summary>
    private async Task SkipTheRoll(Node main, EventBusNode bus, string pass)
    {
        var (screen, end) = await PlayToTheEnd(main, bus, $"{pass}-skip");
        var before = _events.Count;
        end.EmitSignal(BaseButton.SignalName.Pressed);
        await Until(() => After<CreditsShownEvent>(before), "the credits shown");

        // Accept while the credits fade in does not cut them short.
        await Seconds(1.0);
        Accept();
        await Seconds(3.5);
        Check(screen.Visible && screen.Modulate.A > 0.99f, $"Accept during the fade-in closed the credits: alpha {screen.Modulate.A}.");
        Check(After<CreditsEndedEvent>(before) is null, "Accept during the fade-in ended the credits.");

        // Into the first credit's page, while its clip plays.
        await Until(() => After<CreditShownEvent>(before), "the first credit", 10);
        await Seconds(0.2);
        var voice = Descendants(screen).OfType<CreditVoiceNode>().Single();
        Check(voice.Playing, "The voice does not play Ada's clip on her page.");
        // Read as the credits end: the city map, and the voice, are freed soon after.
        bool? speaking = null;
        void OnEnded(DomainEventDto dto)
        {
            if (dto.Value is CreditsEndedEvent)
                speaking ??= voice.Playing;
        }
        bus.DomainEvent += OnEnded;
        Accept();
        var ended = await Until(() => After<CreditsEndedEvent>(before), "the skipped credits' end", 10);
        bus.DomainEvent -= OnEnded;
        Check(ended.Skipped, "The credits cut short did not end as skipped.");
        // Cut short: not every page had shown, and the voice was silenced as they faded out.
        Check(_events.Skip(before).Count(e => e.Event is CreditShownEvent) < _fixture.People.Length,
            "The skipped credits showed every page, as if they had not been cut short.");
        Check(speaking == false, "The voice still plays once the skipped credits have faded out.");
        await Until(() => _events.Skip(Index(ended)).Select(e => e.Event).OfType<SceneChangedEvent>().FirstOrDefault(e => e.ScenePath == StartMenu), "the start menu after the skip", 10);
        Check(_events.Skip(before).Count(e => e.Event is SceneChangeRequestedEvent) == 1, "The skipped credits asked for a scene more than once.");
    }

    /// <summary>Plays the story on the city map until the dialog shows The End; returns the credits and the button.</summary>
    private async Task<(CreditsScreenNode Screen, Button End)> PlayToTheEnd(Node main, EventBusNode bus, string request)
    {
        var before = _events.Count;
        Publish(bus, new StoryImportRequestedEvent(request, StoryFile));
        await Until(() => After<StoryImportedEvent>(before, e => e.RequestId == request), "the import");
        Publish(bus, new SceneChangeRequestedEvent(CityMap));
        await Until(() => After<StoryEndedEvent>(before), "the story's end", 60);

        var column = Descendants(main).OfType<DialogColumnNode>().Single();
        var end = await Until(() => column.GetChildren().OfType<Button>().FirstOrDefault(b => b.Text == DialogColumnNode.EndText), "The End", 20);
        await Seconds(0.6);
        Check(end.Visible && end.Modulate.A > 0.99f, $"The End has not faded in: alpha {end.Modulate.A}.");
        Check(end.HasFocus(), "The End does not have the focus.");
        Check(end.ThemeTypeVariation == DialogColumnNode.EndVariation, $"The End is in the {end.ThemeTypeVariation} variation.");
        return (Descendants(main).OfType<CreditsScreenNode>().Single(), end);
    }

    private static void Accept()
    {
        Input.ParseInputEvent(new InputEventAction { Action = "ui_accept", Pressed = true });
        Input.ParseInputEvent(new InputEventAction { Action = "ui_accept", Pressed = false });
    }

    private static string Font(Control control) => control.GetThemeFont("font").ResourcePath;

    /// <summary>Makes every scene connection of <paramref name="node"/>'s signals, and its descendants', deferred.</summary>
    private static void Defer(Node node, bool recurse = true)
    {
        var nodes = recurse ? Descendants(node).Prepend(node) : [node];
        foreach (var each in nodes)
        {
            foreach (var signal in each.GetSignalList())
            {
                var name = signal["name"].AsStringName();
                foreach (var connection in each.GetSignalConnectionList(name))
                {
                    var callable = connection["callable"].AsCallable();
                    var flags = connection["flags"].AsUInt32();
                    if ((flags & (uint)ConnectFlags.Persist) == 0 || (flags & (uint)ConnectFlags.Deferred) != 0)
                        continue;
                    if (!IsInstanceValid(callable.Target))
                    {
                        // A connection with bound arguments, such as Opened → AnimationPlayer.play("open"), reaches C#
                        // without its target, so it cannot be made again here: it stays as it is.
                        GD.Print($"Left {each.Name}.{name} as it is: its arguments are bound.");
                        continue;
                    }
                    each.Disconnect(name, callable);
                    each.Connect(name, callable, flags | (uint)ConnectFlags.Deferred);
                    GD.Print($"Deferred {each.Name}.{name} -> {callable.Method}");
                }
            }
        }
    }

    private void Capture(string name)
    {
        if (DisplayServer.GetName() == "headless")
            return;
        var directory = OS.GetEnvironment("CREDITS_CAPTURE_DIR");
        var path = $"{(string.IsNullOrEmpty(directory) ? "/tmp" : directory)}/{name}.png";
        GetViewport().GetTexture().GetImage().SavePng(path);
        GD.Print($"Saved {path}");
    }

    private ulong At(IDomainEvent domainEvent) => _events.Last(e => ReferenceEquals(e.Event, domainEvent)).At;

    private int Index(IDomainEvent domainEvent) => _events.FindLastIndex(e => ReferenceEquals(e.Event, domainEvent));

    private T? Last<T>(Func<T, bool>? match = null) where T : class, IDomainEvent =>
        _events.Select(e => e.Event).OfType<T>().LastOrDefault(e => match?.Invoke(e) ?? true);

    private T? After<T>(int index, Func<T, bool>? match = null) where T : class, IDomainEvent =>
        _events.Skip(index).Select(e => e.Event).OfType<T>().FirstOrDefault(e => match?.Invoke(e) ?? true);

    private static void Publish(EventBusNode bus, IDomainEvent value) =>
        bus.OnDomainEvent(new DomainEventDto { Value = value });

    private async Task<T> Until<T>(Func<T?> find, string what, double seconds = 10) where T : class
    {
        var deadline = Time.GetTicksMsec() + (ulong)(seconds * 1000);
        while (true)
        {
            if (find() is { } found)
                return found;
            if (Time.GetTicksMsec() > deadline)
                throw new Exception($"Timed out waiting for {what}.");
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }

    private async Task Seconds(double seconds) =>
        await ToSignal(GetTree().CreateTimer(seconds), SceneTreeTimer.SignalName.Timeout);

    private async Task Frames(int count)
    {
        for (var i = 0; i < count; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private static IEnumerable<Node> Descendants(Node root)
    {
        foreach (var child in root.GetChildren())
        {
            yield return child;
            foreach (var descendant in Descendants(child))
                yield return descendant;
        }
    }
}
