using Heroes.StormReplayParser;
using Heroes.StormReplayParser.Replay;
using Heroes.StormReplayParser.TrackerEvent;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Xml.Linq;

namespace Stormvote
{
    public partial class MainWindow : Window
    {
        private readonly string replaysFolder;

        private const double OverlayWidth = 560;

        private Dictionary<int, PlayerData> playersById = new Dictionary<int, PlayerData>();

        private static readonly Brush RedTeamColor = CreateFrozenBrush(214, 0, 62);
        private static readonly Brush BlueTeamColor = CreateFrozenBrush(50, 129, 255);

        private static Brush CreateFrozenBrush(byte red, byte green, byte blue)
        {
            var brush = new SolidColorBrush(Color.FromRgb(red, green, blue));
            brush.Freeze();
            return brush;
        }

        private static Brush GetTeamColor(StormTeam team) => team switch
        {
            StormTeam.Blue => BlueTeamColor,
            StormTeam.Red => RedTeamColor,
            _ => Brushes.White,
        };

        /// <summary>
        /// Indicates whether all upvotes should be displayed or only those received by a replay owner.
        /// </summary>
        public bool ShowAllUpvotes { get; } = Environment.GetCommandLineArgs().Contains("--all");

        public ObservableCollection<UpvoteMessage> Messages { get; } = new ObservableCollection<UpvoteMessage>();
        private MessageRenderer MessageRenderer;

        private readonly NewReplaysWatcher NewReplaysWatcher;

        public MainWindow()
        {
            InitializeComponent();
            DataContext = this;

            MessageRenderer = new MessageRenderer(Messages);

            replaysFolder = Path.Combine(ResolveGameFolder(), "Accounts");

            // WorkArea is used to not cover the Windows taskbar.
            Rect workArea = SystemParameters.WorkArea;
            Left = workArea.Right - OverlayWidth;
            Top = workArea.Top;
            Width = OverlayWidth;
            Height = workArea.Height;

            NewReplaysWatcher = new NewReplaysWatcher(replaysFolder, ProcessNewReplay);
            NewReplaysWatcher.StartWatching();
        }

        private static string ResolveGameFolder()
        {
            XDocument? config = LoadConfig();
            if (config != null)
            {
                string? gameFolder = config
                    .Root?
                    .Elements()
                    .FirstOrDefault(e => string.Equals(e.Name.LocalName, "GameFolder", StringComparison.OrdinalIgnoreCase))?
                    .Value
                    .Trim()
                    .Trim('"');

                if (!string.IsNullOrWhiteSpace(gameFolder))
                {
                    string expandedGameFolder = Environment.ExpandEnvironmentVariables(gameFolder);
                    Log.Write($"Using game folder \"{expandedGameFolder}\"");
                    return expandedGameFolder;
                }
            }

            string defaultGameFolder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                "Heroes of the Storm"
            );
            Log.Write($"No config.xml with custom game folder setting was found; using default \"{defaultGameFolder}\"");
            return defaultGameFolder;
        }

        private static XDocument? LoadConfig()
        {
            string configPath = Path.Combine(AppContext.BaseDirectory, "config.xml");

            try
            {
                if (!File.Exists(configPath))
                {
                    Log.Write($"Config file {configPath} was not found.");
                    return null;
                }

                Log.Write($"Loaded config file {configPath}");
                return XDocument.Load(configPath);
            }
            catch (Exception exception)
            {
                Log.Write($"Could not read {configPath}: {exception.Message}");
                return null;
            }
        }

        private void ProcessNewReplay(string path)
        {
            List<UpvoteMessage>? upvoteMessages = ParseUpvotes(path, out string failure);

            if (upvoteMessages != null)
            {
                Log.Write($"Parsed {upvoteMessages.Count} upvote message(s) from {Path.GetFileName(path)}");
                MessageRenderer.ShowUpvotes(upvoteMessages);
            }
            else
            {
                MessageBox.Show($"Problem with replay {Path.GetFileName(path)}, details in the log.", "Replay problem", MessageBoxButton.OK, MessageBoxImage.Error);
                Log.Write($"Problem with replay {Path.GetFileName(path)}: {failure}");
            }
        }

        private List<UpvoteMessage>? ParseUpvotes(string replayPath, out string failure)
        {
            failure = string.Empty;

            try
            {
                StormReplayResult stormReplayResult = StormReplay.Parse(replayPath, new ParseOptions()
                {
                    AllowPTR = false,
                    ShouldParseTrackerEvents = true,
                    ShouldParseTrackerUnitEvents = false,
                    ShouldParseGameEvents = false,
                    ShouldKeepGameEvents = false,
                    ShouldParseMessageEvents = false,
                    ShouldParseLicenseCatalog = false,
                });
                StormReplayParseStatus status = stormReplayResult.Status;
                if (status != StormReplayParseStatus.Success)
                {
                    failure = $"Parsing failure: {status}";
                    return null;
                }

                StormReplay replay = stormReplayResult.Replay;

                int replayOwnerId = replay.StormPlayers.Index().First(i => i.Item.IsReplayOwner).Index + 1;
                StormTeam replayOwnerTeam = replay.StormPlayers.First(p => p.IsReplayOwner).Team;

                BuildPlayersByIdMap(replay);

                var upvoteData = replay.TrackerEvents
                    .Where(e => e.TrackerEventType == StormTrackerEventType.StatGameEvent)
                    .Where(e => e.VersionedDecoder?.Structure?[0].ToString() == "\"EndOfGameUpVotesCollected\"")
                    .Select(extractUpvoteDataFromUpvoteEvent)
                    .Where(d => ShowAllUpvotes || d.upvotedId == replayOwnerId)
                    .Select(enrichRawUpvoteDataWithPlayers)
                    .ToList();

                return upvoteData
                    .Select(d => new UpvoteMessage(
                        d.upvoter.hero,
                        d.upvoter.name,
                        d.upvoted.hero,
                        d.upvoted.name,
                        UpvoterColor(d.upvoter, replayOwnerTeam),
                        ShowAllUpvotes ? GetTeamColor(d.upvoted.team) : BlueTeamColor)) // If ShowAllUpvotes is false, the provided color is not used.
                    .ToList();
            }
            catch (Exception exception)
            {
                failure = $"{exception.GetType().Name}: {exception.Message}";
                return null;
            }
        }

        private void BuildPlayersByIdMap(StormReplay replay)
        {
            playersById = replay.StormPlayers
                                .Select((p, index) => new { Index = index + 1, Item = new PlayerData(p.Name, p.PlayerHero!.HeroName, p.Team) })
                                .ToDictionary(i => i.Index, i => i.Item);
        }

        private Brush UpvoterColor(PlayerData upvoter, StormTeam replayOwnerTeam)
        {
            if (ShowAllUpvotes)
            {
                return GetTeamColor(upvoter.team);
            }

            return upvoter.team == replayOwnerTeam ? BlueTeamColor : RedTeamColor;
        }

        private RawUpvoteData extractUpvoteDataFromUpvoteEvent(StormTrackerEvent upvoteEvent)
        {
            // Below is a quite ugly deep request to get info parsed by a 3rd-party library from what looks like that in original:
            //           {
            //                 '_bits': 848,
            //                 '_event': 'NNet.Replay.Tracker.SStatGameEvent',
            //                 '_eventid': 10,
            //                 '_gameloop': 16365,
            //                 'm_eventName': b'EndOfGameUpVotesCollected',
            //                 'm_fixedData': None,
            //                 'm_intData': [{ 'm_key': b'Player', 'm_value': 5},
            //                   { 'm_key': b'Voter', 'm_value': 1},
            //                   { 'm_key': b'UpVotesReceived', 'm_value': 1}],
            //                   'm_stringData': None
            //            }

            var upvotedId = upvoteEvent.VersionedDecoder?.Structure?[2].OptionalData?.ArrayData?.First(ad => ad?.Structure?[0]?.Structure?[0].GetValueAsString() == "Player")?.Structure?[1].GetValueAsUInt32();
            var upvoterId = upvoteEvent.VersionedDecoder?.Structure?[2].OptionalData?.ArrayData?.First(ad => ad?.Structure?[0]?.Structure?[0].GetValueAsString() == "Voter")?.Structure?[1].GetValueAsUInt32();
            if (upvotedId == null || upvoterId == null)
            {
                throw new Exception("Unsupported replay data.");
            }
            return new RawUpvoteData(upvotedId: (int)upvotedId, upvoterId: (int)upvoterId);
        }

        private UpvoteData enrichRawUpvoteDataWithPlayers(RawUpvoteData rawUpvoteData)
        {
            return new UpvoteData(playersById[rawUpvoteData.upvoterId], playersById[rawUpvoteData.upvotedId]);
        }

        private void RemoveMessage_Click(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement { DataContext: UpvoteMessage message })
            {
                Messages.Remove(message);
            }
        }

        protected override void OnClosed(EventArgs e)
        {
            NewReplaysWatcher.Dispose();
            base.OnClosed(e);
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);

            var hwnd = new WindowInteropHelper(this).Handle;
            OverlayInterop.MakeOverlayWindow(hwnd);
            HwndSource.FromHwnd(hwnd)?.AddHook(WndProc);
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            // Never activate the overlay, even when it's clicked, but do not discard the mouse messages.
            if (msg == OverlayInterop.WM_MOUSEACTIVATE)
            {
                handled = true;
                return new IntPtr(OverlayInterop.MA_NOACTIVATE);
            }

            // Do not pass clicks through to the underlying game.
            if (msg == OverlayInterop.WM_NCHITTEST)
            {
                handled = true;
                return OverlayInterop.HTCLIENT;
            }

            return IntPtr.Zero;
        }
    }

    class RawUpvoteData(int upvoterId, int upvotedId)
    {
        public int upvoterId = upvoterId;
        public int upvotedId = upvotedId;
    }

    class UpvoteData(PlayerData upvoter, PlayerData upvoted)
    {
        public PlayerData upvoter = upvoter;
        public PlayerData upvoted = upvoted;
    }

    class PlayerData(string playerName, string heroName, StormTeam playerTeam)
    {
        public string name = playerName;
        public string hero = heroName;
        public StormTeam team = playerTeam;
    }

    public class UpvoteMessage(string upvoterHero, string upvoterName, string upvotedHero, string upvotedName, Brush upvoterColor, Brush upvotedColor)
    {
        public string upvoterHero { get; } = upvoterHero;
        public string upvoterName { get; } = upvoterName;
        public string upvotedHero { get; } = upvotedHero;
        public string upvotedName { get; } = upvotedName;
        public Brush upvoterColor { get; } = upvoterColor;
        public Brush upvotedColor { get; } = upvotedColor;
    }

    class PendingReplay(string path)
    {
        public string path = path;
        public int readAttempts;
    }
}
